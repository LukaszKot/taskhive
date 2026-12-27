data "azurerm_client_config" "current" {}

locals {
  name_suffix = substr(sha1(data.azurerm_resource_group.app.id), 0, 6)
}

resource "azurerm_key_vault" "app" {
  name                       = "kv-taskhive-${local.name_suffix}"
  resource_group_name        = data.azurerm_resource_group.app.name
  location                   = data.azurerm_resource_group.app.location
  tenant_id                  = data.azurerm_client_config.current.tenant_id
  sku_name                   = "standard"
  rbac_authorization_enabled = true
  soft_delete_retention_days = 7
  purge_protection_enabled   = true

  lifecycle {
    prevent_destroy = true
  }
}

resource "azapi_resource" "data_protection_key" {
  type      = "Microsoft.KeyVault/vaults/keys@2024-11-01"
  name      = "data-protection"
  parent_id = azurerm_key_vault.app.id

  body = {
    properties = {
      kty     = "RSA"
      keySize = 2048
      keyOps  = ["wrapKey", "unwrapKey"]
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_role_assignment" "api_key_vault_secrets_user" {
  scope                = azurerm_key_vault.app.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.api.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "api_data_protection_key_user" {
  scope                = azapi_resource.data_protection_key.id
  role_definition_name = "Key Vault Crypto Service Encryption User"
  principal_id         = azurerm_user_assigned_identity.api.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "owner_key_vault_secrets_officer" {
  scope                = azurerm_key_vault.app.id
  role_definition_name = "Key Vault Secrets Officer"
  principal_id         = var.key_vault_secrets_officer_object_id
  principal_type       = "User"
}
