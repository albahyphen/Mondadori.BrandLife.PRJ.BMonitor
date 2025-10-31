# Mondadori.BrandLife.PRJ.BMonitor

This project is a console-style tool that exports data and calls the BMonitor API for Mondadori BrandLife.

Overview
- Project type: .NET Framework console application (TargetFrameworkVersion v4.8).
- Purpose: export data (Export.*) and send it to BMonitor via HTTP APIs.
- Recent changes: Replaced static-token authentication with dynamic Entra ID (Azure AD) client-credentials flow using MSAL. A TokenProvider (MSAL) obtains access tokens and caches them in memory. A BMonitorClient centralizes HTTP calls and attaches the Authorization: Bearer <token> header.

What changed (high level)
- Added Authentication/TokenProvider.cs — MSAL-based ITokenProvider using client credentials flow and in-memory caching.
- Added Clients/BMonitorClient.cs — IBMonitorClient that uses ITokenProvider and an HttpClient registered with DI.
- Added DI bootstrap snippet to Program.cs to register IConfiguration, IMemoryCache, ITokenProvider and IBMonitorClient.
- Added example appsettings.json placeholders (do NOT commit real secrets).
- Updated project to depend on MSAL and Microsoft.Extensions.* NuGet packages (ensure compatible versions for .NET Framework 4.8).

Important security note
DO NOT commit client secrets or any production credentials to the repository. The client secret that was previously discussed must be considered compromised — rotate it immediately in Azure AD App Registration and use a new secret delivered only via a secure channel.

Configuration (recommended)
There are three recommended ways to provide the sensitive ClientSecret and other configuration values:
1. Environment variables (recommended for CI/CD and containers)
2. dotnet user-secrets (recommended for local development)
3. Azure Key Vault (recommended for production)

Configuration keys used
- AzureAd:TenantId
- AzureAd:ClientId
- AzureAd:ClientSecret
- AzureAd:Scope (e.g. api://{app-id}/.default)
- BMonitor:BaseUrl

Examples

1) appsettings.json (placeholders only — do NOT store real secrets in repo)
{
  "AzureAd": {
    "TenantId": "643a8230-e10f-4b05-bcf1-16187a1fdbcd",
    "ClientId": "9d82d308-3adf-4eef-976b-6ad023710e3e",
    "ClientSecret": "<CLIENT_SECRET_FROM_ENV_OR_KEYVAULT>",
    "Scope": "api://9d82d308-3adf-4eef-976b-6ad023710e3e/.default"
  },
  "BMonitor": {
    "BaseUrl": "https://mondadori-02.prod01.apimanagement.eu10.hana.ondemand.com/dev/mbm"
  }
}

2) Environment variables (PowerShell / Bash)
- PowerShell (Windows):
$Env:AzureAd__ClientSecret = "<your-secret>"
$Env:AzureAd__TenantId = "643a8230-e10f-4b05-bcf1-16187a1fdbcd"
$Env:AzureAd__ClientId = "9d82d308-3adf-4eef-976b-6ad023710e3e"

- Bash (Linux/macOS):
export AzureAd__ClientSecret="<your-secret>"
export AzureAd__TenantId="643a8230-e10f-4b05-bcf1-16187a1fdbcd"
export AzureAd__ClientId="9d82d308-3adf-4eef-976b-6ad023710e3e"

Note: Use double underscores `__` to map environment vars to hierarchical configuration keys when using AddEnvironmentVariables().

3) dotnet user-secrets (local dev, if using SDK-style project)
# Initialize once in project directory
dotnet user-secrets init
# Set secret
dotnet user-secrets set "AzureAd:ClientSecret" "<your-secret>"

4) Azure Key Vault (production)
- Store the secret in Key Vault and configure your deployment to provide the secret to the app at runtime. For Azure-hosted apps, prefer Managed Identity and Key Vault reference.

Where to make code changes (integration points)
- Export.Rest or any other class that currently adds the static header (something like `httpClient.DefaultRequestHeaders.Add("bmonitorHeaderToken", staticToken)`) should be refactored to either:
  - Accept an IBMonitorClient in the constructor and use its PostJsonAsync/GetAsync methods (preferred), or
  - Resolve ITokenProvider and set `httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token)` (interim).

Files of interest in the repository
- Authentication/TokenProvider.cs — MSAL-based token provider (ITokenProvider)
- Clients/BMonitorClient.cs — HttpClient wrapper that attaches Authorization header
- Program.cs — contains the bootstrap snippet to register DI and services
- Export/Rest.cs — update this file to use IBMonitorClient or ITokenProvider (search for bmonitorHeaderToken or urlBMonitor)
- Mondadori.BrandLife.PRJ.BMonitor.csproj — ensure the required NuGet package references are added and compatible with .NET Framework 4.8

How to test locally
1. Ensure you rotated the compromised client secret in Azure AD and have a valid client_id and tenant_id.
2. Set the environment variables or user-secrets for AzureAd:ClientSecret, AzureAd:ClientId and AzureAd:TenantId.
3. Build the project in Visual Studio (or with dotnet build if supported).
4. Run and verify TokenProvider can acquire a token. You can add temporary logging to print token acquisition success (do not log the token itself).
5. Execute the export path that calls BMonitor. Verify that outbound requests include an Authorization: Bearer <token> header (use a proxy or logs) and BMonitor responds as expected.

Troubleshooting
- Token acquisition failures:
  - Verify TenantId, ClientId and ClientSecret are correct.
  - Verify the App Registration has the proper application permissions and admin consent for the target scope (api://{app-id}/.default).
  - Check network connectivity to https://login.microsoftonline.com/.
- 401/403 from BMonitor:
  - Ensure the token audience/scope is what BMonitor expects (api://{bmonitor-app-id}/.default).
  - Verify API Management or BMonitor is configured to accept Azure AD tokens issued for the client app.

Testing token manually (curl)
The MSAL TokenProvider handles token acquisition programmatically, but you can test the token endpoint manually (use only for testing; do not store secrets in scripts):

curl -X POST "https://login.microsoftonline.com/<tenant>/oauth2/v2.0/token" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "client_id=<client-id>&client_secret=<client-secret>&scope=api://<app-id>/.default&grant_type=client_credentials"

CI/CD guidance
- Do not store secrets in repo. Configure the secret in your CI/CD provider's secure variables and map them to environment variables in the build/runtime environment.
- For Azure pipelines, use pipeline variables or Key Vault task to inject secrets at runtime.

Acknowledgements
- Token flow implemented using MSAL (Microsoft.Identity.Client) with client-credentials and a lightweight in-memory cache to reduce token requests.
