# The React web app on Static Web Apps Free (ADR-0002), deployed separately
# from the API so it loads while the API is scaled to zero.
#
# Terraform only creates the app. CI builds web/ and uploads it with the
# deploy action (.github/workflows/web.yml), fetching the deployment token at
# run time, so there's no repository link here.

resource "azurerm_static_web_app" "web" {
  name                = "stapp-taskhive"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = "westeurope" # Static Web Apps only run in a few regions
  sku_tier            = "Free"
  sku_size            = "Free"

  # PR previews. Free allows 3 at a time; CI closes each one when its PR
  # closes.
  preview_environments_enabled = true

  # A deploy with the deployment token records the repository and branch on
  # the app, which Terraform would otherwise try to clear.
  lifecycle {
    ignore_changes = [repository_branch, repository_url]
  }
}
