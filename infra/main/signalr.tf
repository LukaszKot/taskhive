resource "azurerm_signalr_service" "app" {
  name                = "sigr-taskhive-${local.name_suffix}"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = "westeurope"
  service_mode        = "Serverless"
  local_auth_enabled  = false

  sku {
    name     = "Free_F1"
    capacity = 1
  }
}

resource "azurerm_role_assignment" "api_signalr_owner" {
  scope                = azurerm_signalr_service.app.id
  role_definition_name = "SignalR Service Owner"
  principal_id         = azurerm_user_assigned_identity.api.principal_id
  principal_type       = "ServicePrincipal"
}
