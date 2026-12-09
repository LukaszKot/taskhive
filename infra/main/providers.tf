terraform {
  required_version = ">= 1.7.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = ">= 4.2.0, < 5.0.0"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = ">= 3.10.0, < 4.0.0"
    }
    msgraph = {
      source  = "microsoft/msgraph"
      version = ">= 0.6.0, < 0.7.0"
    }
  }

  # Partial config on purpose. The state account and container come from
  # platform's bootstrap (platform ADR-0007) and are passed with
  # `-backend-config` at `terraform init` in CI
  # (.github/workflows/terraform.yml). See infra/README.md.
  backend "azurerm" {}
}

# The subscription comes from ARM_SUBSCRIPTION_ID, set in CI.
provider "azurerm" {
  features {}
}

# The External ID tenant, not the subscription's (ADR-0006). Both sign in as
# taskhive-github-actions-identity, which lives in that tenant, with its own
# federated token; the ARM_* variables name the workforce identity instead.
provider "azuread" {
  tenant_id = var.external_id_tenant_id
  client_id = var.external_id_ci_client_id
  use_oidc  = true
}

provider "msgraph" {
  tenant_id = var.external_id_tenant_id
  client_id = var.external_id_ci_client_id
  use_oidc  = true
}
