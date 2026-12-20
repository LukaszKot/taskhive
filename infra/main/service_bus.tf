resource "azurerm_servicebus_namespace" "app" {
  name                = "sbns-taskhive"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = "westeurope"
  sku                 = "Basic"
  local_auth_enabled  = false
  minimum_tls_version = "1.2"
}

resource "azurerm_servicebus_queue" "background_work" {
  name         = "background-work"
  namespace_id = azurerm_servicebus_namespace.app.id
}

resource "azurerm_role_assignment" "api_service_bus_sender" {
  scope                = azurerm_servicebus_queue.background_work.id
  role_definition_name = "Azure Service Bus Data Sender"
  principal_id         = azurerm_user_assigned_identity.api.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "api_service_bus_receiver" {
  scope                = azurerm_servicebus_queue.background_work.id
  role_definition_name = "Azure Service Bus Data Receiver"
  principal_id         = azurerm_user_assigned_identity.api.principal_id
  principal_type       = "ServicePrincipal"
}
