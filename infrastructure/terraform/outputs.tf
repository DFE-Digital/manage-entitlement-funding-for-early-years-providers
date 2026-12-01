output "environment" {
  description = "Environment associated with this Terraform state."
  value       = var.environment
}

output "deployment" {
  description = "Application deployment associated with this Terraform state."
  value       = var.deployment
}

output "api_app_name" {
  description = "API App Service name."
  value       = azurerm_linux_web_app.api.name
}

output "web_app_name" {
  description = "Web App Service name."
  value       = azurerm_linux_web_app.web.name
}

output "web_url" {
  description = "HTTPS App Service URL for the Basic Auth-protected Web app."
  value       = "https://${azurerm_linux_web_app.web.default_hostname}"
}

output "resource_group_name" {
  description = "Resource group containing all resources for this deployment."
  value       = azurerm_resource_group.application.name
}

output "sql_server_name" {
  description = "Azure SQL logical server name (used to open a temporary firewall rule for migrations)."
  value       = azurerm_mssql_server.application.name
}

output "sql_connection_string" {
  description = "Connection string used by the EF Core migration bundle."
  value       = "Server=tcp:${azurerm_mssql_server.application.fully_qualified_domain_name},1433;Database=${azurerm_mssql_database.application.name};User ID=${azurerm_mssql_server.application.administrator_login};Password=${random_password.sql_admin.result};Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
  sensitive   = true
}
