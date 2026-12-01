# AzurePrivateNetworkingLab

A small .NET 9 ASP.NET Core Web API for learning how an App Service reaches Azure Key Vault and Blob Storage first over their public service endpoints, then over private endpoints. Application Insights records requests, dependency telemetry, and application logs.

## Architecture

```text
Browser / curl / Swagger
        |
        v
Azure App Service (system-assigned managed identity)
        |  outbound: public endpoints, then VNet integration
        +---- Key Vault (secrets)
        +---- Storage account (Blob service)
        +---- Application Insights (telemetry)
```

The web app remains reachable at its App Service URL in this lab. The migration makes Key Vault and Blob Storage private. A private endpoint for the web app itself is a separate inbound networking change.

## API

| Method and path | Purpose |
| --- | --- |
| `GET /api/health` | Checks the app, Key Vault, and Blob Storage. Returns the requested `Healthy`/`Connected` values when all dependencies work, otherwise `503` and `Disconnected`. |
| `GET /api/keyvault/secret/{secretName}` | Reads a secret. The response includes its value; protect this demo endpoint before exposing it beyond a lab. |
| `POST /api/storage/upload` | Uploads multipart form data using the field name `file`; creates `lab-files` if needed; returns the blob URL. |
| `GET /api/storage/download/{fileName}` | Streams a stored file. |
| `GET /api/storage/list` | Lists blob names, URLs, and sizes. |
| `/swagger` | Swagger UI. |

## Prerequisites

- .NET 9 SDK
- Azure CLI, logged in with `az login`
- An Azure subscription where you can create resources and role assignments
- For private networking: an App Service plan that supports regional VNet integration (Basic or higher), a VNet, and unused subnets

## Run locally

1. Copy the resource URLs into `src/AzurePrivateNetworkingLab/appsettings.json`, or set environment variables:

   ```powershell
   $env:KeyVaultUri = 'https://<vault-name>.vault.azure.net/'
   $env:BlobStorageUrl = 'https://<storage-name>.blob.core.windows.net/'
   $env:ApplicationInsights__ConnectionString = '<connection-string>'
   ```

2. Sign in and run:

   ```powershell
   az login
   dotnet run --project src/AzurePrivateNetworkingLab
   ```

   The local Azure CLI identity needs the same Key Vault and Storage data roles listed below. Open the Swagger URL printed by `dotnet run`.

   If you installed the SDK to the user-local folder used in this lab, add it to the current PowerShell session first:

   ```powershell
   $env:PATH = "$env:LOCALAPPDATA\Programs\dotnet9;$env:PATH"
   $env:DOTNET_CLI_HOME = "$PWD\.dotnet-cli"
   dotnet --version
   dotnet run --project src/AzurePrivateNetworkingLab
   ```

## Public-to-private deployment lab

Use globally unique names. The example commands use Bash syntax; substitute your own values and run in Azure Cloud Shell or a Bash terminal with Azure CLI. Keep the same values for the later steps.

```bash
az login
az account set --subscription "<subscription-id>"
LOCATION=eastus
RG=rg-azure-private-networking-lab
APP=app-<unique-suffix>
PLAN=plan-azure-private-networking-lab
KV=kv-<unique-suffix>
STORAGE=st<unique-lowercase-suffix>
LAW=law-azure-private-networking-lab
APPINSIGHTS=appi-azure-private-networking-lab
```

### Step 1: Create the resource group

```bash
az group create --name "$RG" --location "$LOCATION"
```

### Step 2: Create the App Service

Create a Linux Basic plan for this learning lab, or reuse a compatible plan in the same region. Basic and higher App Service tiers support regional VNet integration; Free and Shared tiers do not. App Service plans incur ongoing charges, and Key Vault/Storage private endpoints have their own charges. Check the current pricing for your region before creating paid resources.

```bash
az appservice plan create --name "$PLAN" --resource-group "$RG" --location "$LOCATION" --is-linux --sku B1
az webapp create --name "$APP" --resource-group "$RG" --plan "$PLAN" --runtime "DOTNETCORE:9.0"
az webapp config appsettings set --name "$APP" --resource-group "$RG" --settings ASPNETCORE_ENVIRONMENT=Production
```

### Step 3: Create Key Vault

For the initial public-access phase, allow public network access. The firewall default permits network requests; authorization is still enforced by Entra ID roles.

```bash
az keyvault create --name "$KV" --resource-group "$RG" --location "$LOCATION" --enable-rbac-authorization true --public-network-access Enabled
az keyvault secret set --vault-name "$KV" --name LabGreeting --value "Hello from Key Vault"
```

### Step 4: Create Storage Account

```bash
az storage account create --name "$STORAGE" --resource-group "$RG" --location "$LOCATION" --sku Standard_LRS --kind StorageV2 --allow-blob-public-access false --public-network-access Enabled
```

No storage account key is used by the application. Blob access is authorized through Entra ID.

### Step 5: Enable Managed Identity

Enable the App Service system-assigned identity and save its principal ID:

```bash
PRINCIPAL_ID=$(az webapp identity assign --name "$APP" --resource-group "$RG" --query principalId --output tsv)
```

### Step 6: Grant Key Vault Secrets User

```bash
KV_ID=$(az keyvault show --name "$KV" --resource-group "$RG" --query id --output tsv)
az role assignment create --assignee-object-id "$PRINCIPAL_ID" --assignee-principal-type ServicePrincipal --role "Key Vault Secrets User" --scope "$KV_ID"
```

### Step 7: Grant Storage Blob Data Contributor

```bash
STORAGE_ID=$(az storage account show --name "$STORAGE" --resource-group "$RG" --query id --output tsv)
az role assignment create --assignee-object-id "$PRINCIPAL_ID" --assignee-principal-type ServicePrincipal --role "Storage Blob Data Contributor" --scope "$STORAGE_ID"
```

Role assignments can take several minutes to propagate. The Key Vault health check enumerates secret properties, so its identity needs list permission; `Key Vault Secrets User` includes it.

### Step 8: Configure and deploy to App Service

Create an Application Insights resource and configure its connection string:

```bash
az monitor log-analytics workspace create --resource-group "$RG" --workspace-name "$LAW" --location "$LOCATION"
LAW_ID=$(az monitor log-analytics workspace show --resource-group "$RG" --workspace-name "$LAW" --query id --output tsv)
az monitor app-insights component create --app "$APPINSIGHTS" --location "$LOCATION" --resource-group "$RG" --workspace "$LAW_ID"
AI_CONNECTION=$(az monitor app-insights component show --app "$APPINSIGHTS" --resource-group "$RG" --query connectionString --output tsv)
az webapp config appsettings set --name "$APP" --resource-group "$RG" --settings "KeyVaultUri=https://${KV}.vault.azure.net/" "BlobStorageUrl=https://${STORAGE}.blob.core.windows.net/" "ContainerName=lab-files" "ApplicationInsights__ConnectionString=$AI_CONNECTION"
dotnet publish src/AzurePrivateNetworkingLab/AzurePrivateNetworkingLab.csproj --configuration Release --output ./publish
cd publish && zip -r ../app.zip . && cd ..
az webapp deploy --name "$APP" --resource-group "$RG" --src-path ./app.zip --type zip
```

On Windows PowerShell, create the deployment archive with `Compress-Archive -Path ./publish/* -DestinationPath ./app.zip -Force` after publishing. App Service automatically uses the system-assigned identity via `DefaultAzureCredential`; no client secret or storage key is configured.

### Step 9: Validate public-access architecture

```bash
curl "https://${APP}.azurewebsites.net/api/health"
curl "https://${APP}.azurewebsites.net/api/keyvault/secret/LabGreeting"
```

Expect `Healthy`, `Connected`, `Connected` and a secret response. Upload a file through Swagger (`/swagger`) with multipart field `file`, then list and download it. In Azure Portal, check App Service **Log stream** and Application Insights **Logs** / **Transaction search**. The service requests should resolve to their ordinary public endpoint addresses at this stage.

### Steps 10–13: Prepare the private network

These steps are elaborated in [PUBLIC_TO_PRIVATE_MIGRATION_GUIDE.md](PUBLIC_TO_PRIVATE_MIGRATION_GUIDE.md). Plan address ranges and subnet capacity before creating the endpoints. The example layout is:

| Subnet | Purpose | Notes |
| --- | --- | --- |
| `snet-appsvc-integration` | App Service outbound VNet integration | Delegated to `Microsoft.Web/serverFarms`; use a dedicated subnet, commonly `/26` or larger. |
| `snet-private-endpoints` | Key Vault and Blob private endpoints | Dedicated subnet; do not delegate it to App Service. |

Create/link private DNS zones `privatelink.vaultcore.azure.net` and `privatelink.blob.core.windows.net` to the VNet, then create a Key Vault endpoint for the `vault` subresource and a Storage endpoint for the `blob` subresource. Enable regional VNet integration on the App Service using the integration subnet. Keep service public access enabled during DNS and connectivity validation.

### Step 14: Disable public access

Only do this after the application resolves each normal service hostname to the private endpoint address from its integrated VNet and the checks in the migration guide pass.

```bash
az keyvault update --name "$KV" --resource-group "$RG" --public-network-access Disabled
az storage account update --name "$STORAGE" --resource-group "$RG" --public-network-access Disabled
```

### Step 15: Validate after migration

Repeat health, secret, upload, list, and download calls. Verify the private endpoint connection is approved, the DNS zones are linked, and Application Insights shows successful dependencies. From a machine outside the VNet, public service access should fail after public access is disabled; the app should continue to work because its outbound requests use VNet integration. For troubleshooting and rollback, follow the guide.

## Configuration reference

| Setting | Description |
| --- | --- |
| `KeyVaultUri` | Key Vault HTTPS service URI. |
| `BlobStorageUrl` | Storage account Blob service HTTPS URI. |
| `ContainerName` | Blob container; defaults to `lab-files`. |
| `ApplicationInsights:ConnectionString` | Optional Application Insights connection string. In App Service, configure as `ApplicationInsights__ConnectionString`. |

The Azure SDKs use `DefaultAzureCredential`: locally this can use `az login`; in App Service it uses the managed identity. In production, secure the secret-read API, validate upload filenames/content, and add request size limits appropriate to the workload.
