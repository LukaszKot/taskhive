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

# The app takes the environment's region (West Europe), not the resource
# group's.
resource "azurerm_container_app" "api" {
  name                         = "ca-taskhive-api"
  resource_group_name          = data.azurerm_resource_group.app.name
  container_app_environment_id = var.container_apps_environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"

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
    # One replica until PA-105 persists the Data Protection keys: without a
    # shared key ring, a second replica can't read the first one's cookies
    # and tokens.
    max_replicas = 1

    # PA-256 adds the Service Bus queue rule.
    http_scale_rule {
      name                = "http"
      concurrent_requests = "10"
    }

    container {
      name   = "api"
      image  = "ghcr.io/lukaszkot/taskhive-api:latest"
      cpu    = 0.25
      memory = "0.5Gi"
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}
