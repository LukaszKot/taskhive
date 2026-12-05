# Created by platform's bootstrap (platform ADR-0007), not here.
data "azurerm_resource_group" "app" {
  name = var.resource_group_name
}
