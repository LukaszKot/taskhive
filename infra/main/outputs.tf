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
