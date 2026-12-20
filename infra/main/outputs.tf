output "api_fqdn" {
  description = "The API's public ingress FQDN."
  value       = azurerm_container_app.api.ingress[0].fqdn
}

# Identifiers, so sensitive: apply logs are public. Later tickets read them
# for role assignments and the database user; see infra/README.md.
output "api_identity_client_id" {
  value     = azurerm_user_assigned_identity.api.client_id
  sensitive = true
}

output "api_identity_principal_id" {
  value     = azurerm_user_assigned_identity.api.principal_id
  sensitive = true
}

output "migrate_identity_client_id" {
  value     = azurerm_user_assigned_identity.migrate.client_id
  sensitive = true
}

output "migrate_identity_principal_id" {
  value     = azurerm_user_assigned_identity.migrate.principal_id
  sensitive = true
}

output "web_default_hostname" {
  description = "The web app's default hostname on Static Web Apps."
  value       = azurerm_static_web_app.web.default_host_name
}

output "api_client_id" {
  value = azuread_application.api.client_id
}

output "api_scope" {
  value = "${azuread_application_identifier_uri.api.identifier_uri}/access_as_user"
}

output "web_client_id" {
  value = azuread_application.web.client_id
}

output "ios_client_id" {
  value = azuread_application.ios.client_id
}

output "service_bus_namespace" {
  description = "The Service Bus namespace for background work."
  value       = azurerm_servicebus_namespace.app.name
}

output "service_bus_queue" {
  description = "The queue the API publishes background work to and consumes it from."
  value       = azurerm_servicebus_queue.background_work.name
}
