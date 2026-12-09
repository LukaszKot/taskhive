# TaskHive's registrations and user flow in the shared External ID tenant
# (ADR-0006). The azuread and msgraph providers sign in to that tenant as
# taskhive-github-actions-identity, which owns everything here; it's created by
# hand once, see infra/README.md.

locals {
  # Any fixed UUID: the scope's ID must not change once clients use it.
  api_scope_id = "8e925e9c-841e-4fa0-9dc1-815cfe49e44b"

  web_origin = "https://${azurerm_static_web_app.web.default_host_name}"
  owners     = [data.azuread_client_config.ci.object_id]
}

data "azuread_client_config" "ci" {}

data "azuread_application_published_app_ids" "well_known" {}

data "azuread_service_principal" "graph" {
  client_id = data.azuread_application_published_app_ids.well_known.result["MicrosoftGraph"]
}

resource "azuread_application" "api" {
  display_name     = "taskhive-api"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  api {
    requested_access_token_version = 2

    oauth2_permission_scope {
      id                         = local.api_scope_id
      value                      = "access_as_user"
      type                       = "User"
      enabled                    = true
      admin_consent_display_name = "Use TaskHive"
      admin_consent_description  = "Lets the app call the TaskHive API as the signed-in user."
      user_consent_display_name  = "Use TaskHive"
      user_consent_description   = "Lets the app call the TaskHive API as you."
    }
  }

  # /api/v1/me returns it; v2 access tokens carry name and oid already.
  optional_claims {
    access_token {
      name = "email"
    }
  }

  lifecycle {
    prevent_destroy = true
    # Managed by azuread_application_identifier_uri.api, since the URI
    # contains this app's own client ID.
    ignore_changes = [identifier_uris]
  }
}

resource "azuread_application_identifier_uri" "api" {
  application_id = azuread_application.api.id
  identifier_uri = "api://${azuread_application.api.client_id}"
}

# PR previews get no redirect URI: SPA redirect URIs can't use wildcards.
resource "azuread_application" "web" {
  display_name     = "taskhive-web"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  single_page_application {
    redirect_uris = ["${local.web_origin}/", "http://localhost:5173/"]
  }

  required_resource_access {
    resource_app_id = data.azuread_service_principal.graph.client_id

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["openid"]
      type = "Scope"
    }

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["offline_access"]
      type = "Scope"
    }
  }

  required_resource_access {
    resource_app_id = azuread_application.api.client_id

    resource_access {
      id   = local.api_scope_id
      type = "Scope"
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

# The iPhone app (PA-155), bundle ID com.lukaszkot.taskhive.
resource "azuread_application" "ios" {
  display_name     = "taskhive-ios"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  public_client {
    redirect_uris = ["msauth.com.lukaszkot.taskhive://auth"]
  }

  required_resource_access {
    resource_app_id = data.azuread_service_principal.graph.client_id

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["openid"]
      type = "Scope"
    }

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["offline_access"]
      type = "Scope"
    }
  }

  required_resource_access {
    resource_app_id = azuread_application.api.client_id

    resource_access {
      id   = local.api_scope_id
      type = "Scope"
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azuread_service_principal" "api" {
  client_id = azuread_application.api.client_id
  owners    = local.owners
}

resource "azuread_service_principal" "web" {
  client_id = azuread_application.web.client_id
  owners    = local.owners
}

resource "azuread_service_principal" "ios" {
  client_id = azuread_application.ios.client_id
  owners    = local.owners
}

# Consent to the API scope, which External ID users can't give themselves.
resource "azuread_application_pre_authorized" "web" {
  application_id       = azuread_application.api.id
  authorized_client_id = azuread_application.web.client_id
  permission_ids       = [local.api_scope_id]
}

resource "azuread_application_pre_authorized" "ios" {
  application_id       = azuread_application.api.id
  authorized_client_id = azuread_application.ios.client_id
  permission_ids       = [local.api_scope_id]
}

# Admin consent to sign-in itself, for all users. Through Graph directly:
# azuread's grant resource needs Directory.ReadWrite.All, Graph only
# DelegatedPermissionGrant.ReadWrite.All.
resource "msgraph_resource" "web_sign_in_consent" {
  url = "oauth2PermissionGrants"
  body = {
    clientId    = azuread_service_principal.web.object_id
    consentType = "AllPrincipals"
    resourceId  = data.azuread_service_principal.graph.object_id
    scope       = "openid offline_access"
  }
}

resource "msgraph_resource" "ios_sign_in_consent" {
  url = "oauth2PermissionGrants"
  body = {
    clientId    = azuread_service_principal.ios.object_id
    consentType = "AllPrincipals"
    resourceId  = data.azuread_service_principal.graph.object_id
    scope       = "openid offline_access"
  }
}

# Email with password, sign-up off: people join only by invitation (ADR-0006,
# PA-113 adds the invitation check). The linked apps are set at creation;
# changing them may replace the flow.
resource "msgraph_resource" "user_flow" {
  url = "identity/authenticationEventsFlows"
  body = {
    "@odata.type" = "#microsoft.graph.externalUsersSelfServiceSignUpEventsFlow"
    displayName   = "taskhive"
    conditions = {
      applications = {
        includeApplications = [
          { appId = azuread_application.web.client_id },
          { appId = azuread_application.ios.client_id },
        ]
      }
    }
    onInteractiveAuthFlowStart = {
      "@odata.type"   = "#microsoft.graph.onInteractiveAuthFlowStartExternalUsersSelfServiceSignUp"
      isSignUpAllowed = false
    }
    onAuthenticationMethodLoadStart = {
      "@odata.type"     = "#microsoft.graph.onAuthenticationMethodLoadStartExternalUsersSelfServiceSignUp"
      identityProviders = [{ id = "EmailPassword-OAUTH" }]
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}
