# The API container app in platform's shared Container Apps environment
# (ADR-0002, platform ADR-0004). There's no Jobs app (ADR-0001). The image is
# a public GHCR package, so there's no registry block.
#
# Terraform only sets the first image. CI rolls out each new sha- tag
# (.github/workflows/ci.yml, deploy job), so the image is ignored here.

resource "azurerm_user_assigned_identity" "api" {
  name                = "id-taskhive-api"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}

# Runs the EF Core migrations, so it's the only identity with DDL rights in
# the database (db_owner, granted by platform). The API's stays data-only.
resource "azurerm_user_assigned_identity" "migrate" {
  name                = "id-taskhive-migrate"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}

# Entra-only (platform ADR-0005): each identity signs in as itself, selected
# by its client ID. Sensitive, because the server FQDN is.
locals {
  sql_connection_string = "Server=tcp:${var.sql_server_fqdn},1433;Database=${var.sql_database_name};Authentication=Active Directory Managed Identity;Encrypt=True"
}

# The app takes the environment's region (West Europe), not the resource
# group's.
resource "azurerm_container_app" "api" {
  name                         = "ca-taskhive-api"
  resource_group_name          = data.azurerm_resource_group.app.name
  container_app_environment_id = var.container_apps_environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = { app = "taskhive" }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.api.id]
  }

  # Container Apps ingress only serves TLS 1.2 and 1.3; there's no setting
  # for it on the app.
  ingress {
    external_enabled           = true
    target_port                = 8080
    allow_insecure_connections = false

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0
    max_replicas = 1

    http_scale_rule {
      name                = "http"
      concurrent_requests = "10"
    }

    custom_scale_rule {
      name             = "service-bus"
      custom_rule_type = "azure-servicebus"
      identity_id      = azurerm_user_assigned_identity.api.id
      metadata = {
        namespace = azurerm_servicebus_namespace.app.name
        queueName = azurerm_servicebus_queue.background_work.name
      }
    }

    container {
      name   = "api"
      image  = "ghcr.io/lukaszkot/taskhive-api:latest"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__TaskHive"
        value = "${local.sql_connection_string};User Id=${azurerm_user_assigned_identity.api.client_id}"
      }

      env {
        name  = "Authentication__Authority"
        value = "${trimsuffix(var.external_id_authority, "/")}/${var.external_id_tenant_id}/v2.0"
      }

      env {
        name  = "Authentication__Audience"
        value = azuread_application.api.client_id
      }

      env {
        name  = "Cors__AllowedOrigins__0"
        value = local.web_origin
      }

      env {
        name  = "ServiceBus__FullyQualifiedNamespace"
        value = "${azurerm_servicebus_namespace.app.name}.servicebus.windows.net"
      }

      env {
        name  = "ServiceBus__QueueName"
        value = azurerm_servicebus_queue.background_work.name
      }

      env {
        name  = "AZURE_CLIENT_ID"
        value = azurerm_user_assigned_identity.api.client_id
      }

      env {
        name  = "DataProtection__BlobUri"
        value = "${azurerm_storage_account.app.primary_blob_endpoint}${azurerm_storage_container.data_protection.name}/keys.xml"
      }

      env {
        name  = "DataProtection__KeyIdentifier"
        value = "${azurerm_key_vault.app.vault_uri}keys/${azapi_resource.data_protection_key.name}"
      }

      env {
        name  = "SignalR__Endpoint"
        value = "https://${azurerm_signalr_service.app.hostname}"
      }
    }
  }

  depends_on = [
    azurerm_role_assignment.api_service_bus_sender,
    azurerm_role_assignment.api_service_bus_receiver,
    azurerm_role_assignment.api_data_protection_contributor,
    azurerm_role_assignment.api_data_protection_key_user,
    azurerm_role_assignment.api_signalr_owner,
  ]

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}

# Applies EF Core migrations, started by CI before each API rollout
# (ADR-0004). It runs the API image with the argument `migrate`, as
# id-taskhive-migrate, the only identity with DDL rights. Like the app, its
# image is ignored here and set by CI.
resource "azurerm_container_app_job" "migrate" {
  name                         = "caj-taskhive-migrate"
  resource_group_name          = data.azurerm_resource_group.app.name
  location                     = "westeurope" # the shared environment's region; a job has to name it
  container_app_environment_id = var.container_apps_environment_id
  workload_profile_name        = "Consumption"
  replica_timeout_in_seconds   = 600
  # A failed migration fails the execution, and CI stops; no blind retries.
  replica_retry_limit = 0

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.migrate.id]
  }

  manual_trigger_config {
    parallelism              = 1
    replica_completion_count = 1
  }

  template {
    container {
      name   = "migrate"
      image  = "ghcr.io/lukaszkot/taskhive-api:latest"
      args   = ["migrate"]
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__TaskHive"
        value = "${local.sql_connection_string};User Id=${azurerm_user_assigned_identity.migrate.client_id}"
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}
