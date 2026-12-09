# Deploying InnSide

InnSide runs on Azure as one App Service (`InnSide.Web`, which also serves the web app) and one PostgreSQL Flexible Server. The AppHost is for local development only; it isn't deployed.

- **Infrastructure:** `infra/main.bicep`, deployed by the **Infrastructure** workflow (`.github/workflows/infra.yml`).
- **App:** the **deploy** job in **CI** (`.github/workflows/ci.yml`) publishes `InnSide.Web` after the tests pass on every push to `main`.
- Both sign in to Azure with **OIDC** through the GitHub environment `production`, so there are no stored Azure credentials.

## What gets created

| Resource | Tier | About |
|---|---|---|
| App Service plan | Linux B1, 1 instance | ~$13/month |
| Web app `innside-<suffix>` | .NET 11, WebSockets on, HTTPS only | |
| PostgreSQL Flexible Server `innside-db-<suffix>` | Burstable B1ms, 32 GB | ~$15/month with storage |
| Database `innsidedb` | | |

Roughly $30/month while it exists. Prices are approximate, so check the [pricing calculator](https://azure.microsoft.com/pricing/calculator/) for your region. Delete the resource group after the pitch to stop paying.

The app runs with `ASPNETCORE_ENVIRONMENT=Demo` and `Demo__Enabled=true`. On first start it applies the migrations and seeds the demo hotel and its staff (password `Demo123!`).

## One-time setup

You need the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli), the [GitHub CLI](https://cli.github.com/), and rights to create resources and app registrations in your Azure subscription.

### 1. Resource group

```bash
az login
az account set --subscription "<subscription name or id>"
az provider register --namespace Microsoft.Web
az provider register --namespace Microsoft.DBforPostgreSQL
az group create --name rg-innside --location eastus2
```

Pick a region that offers App Service with .NET 11 on Linux and PostgreSQL Flexible Server.

### 2. An identity GitHub Actions can sign in as

The identity is an app registration with a federated credential, so GitHub gets short-lived tokens, and only for jobs running in the `production` environment.

```bash
appId=$(az ad app create --display-name "github-innside-deploy" --query appId -o tsv)
az ad sp create --id "$appId"

az ad app federated-credential create --id "$appId" --parameters '{
  "name": "github-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:rmnaderdev/InnSide:environment:production",
  "audiences": ["api://AzureADTokenExchange"]
}'

# Contributor on the resource group only: enough to deploy the Bicep and the app.
az role assignment create --assignee "$appId" --role Contributor \
  --scope "$(az group show --name rg-innside --query id -o tsv)"
```

If the repository moves or is renamed, update `subject`.

### 3. GitHub environment, variables and secret

```bash
gh api -X PUT repos/rmnaderdev/InnSide/environments/production

gh variable set AZURE_CLIENT_ID       --env production --body "$appId"
gh variable set AZURE_TENANT_ID       --env production --body "$(az account show --query tenantId -o tsv)"
gh variable set AZURE_SUBSCRIPTION_ID --env production --body "$(az account show --query id -o tsv)"
gh variable set AZURE_RESOURCE_GROUP  --env production --body "rg-innside"

# PostgreSQL's administrator password: 8–128 characters, from at least three of upper case, lower case, digits and symbols.
gh secret set POSTGRES_ADMIN_PASSWORD --env production
```

Optional: in **Settings → Environments → production**, add yourself as a required reviewer, so every deploy waits for your approval.

### 4. Create the infrastructure

Run **Actions → Infrastructure → Run workflow** on `main`. It takes about 10 minutes, mostly creating the database. The run's last step prints the outputs, including `webAppUrl`.

### 5. Deploy the app

Push to `main`, or re-run the latest **CI** run on `main`. After the tests pass, the **deploy** job publishes `InnSide.Web` and waits for the site to answer. The first start applies the migrations and seeds the demo. The `production` environment page links to the site.

## After that

- **Every push to `main`** that touches code deploys the app after the tests pass. Pushes that only touch docs or Markdown skip CI, and so skip the deploy.
- **Changes under `infra/`** redeploy the infrastructure when they reach `main`. Pull requests that touch `infra/` only validate the template.
- **Before the pitch:** sign in as `jordan`, open the account menu (your avatar on Home), and choose **Reset demo data**. Every request, room update, shift note and message goes back to the seeded demo with fresh times, and every open screen reloads.
- **Presenter notes from a dry run of the demo script:**
  - Before step 6, have Maria's phone open on **Messages → Housekeeping**. Messages don't show a toast, and detail screens (a request, a room) have no nav badge, so "Thanks Maria!" only lands live if she's on Messages or in the channel.
  - In step 5, type a note such as "Leaking faucet" before tapping **Post update + send to Maintenance**. The note becomes the request's title on Dave's queue; without one, it's just "Needs maintenance".
  - After claiming R-1047, "Update room 305" opens the room, and Back returns to the request, so Maria can mark it done.
- **The Android app:** build it against the site:
  ```bash
  dotnet build src/InnSide.Maui -t:Run -f net11.0-android -p:InnSideApiBaseUrl=https://innside-<suffix>.azurewebsites.net/
  ```

## Troubleshooting

- **The site doesn't start, or the deploy's last step times out.** Watch the log with `az webapp log tail -g rg-innside -n innside-<suffix>`.
  - If App Service doesn't offer `DOTNETCORE|11.0` in your region yet, publish self-contained instead: add `--self-contained -r linux-x64` to the deploy job's `dotnet publish`.
  - A database connection error usually means the server is still being created, or the `AllowAzureServices` firewall rule is missing.
- **`azure/login` fails with "no matching federated identity".** The credential's `subject` must match the repository and the environment name, `production`, exactly.
- **Changing the database password.** Update the `POSTGRES_ADMIN_PASSWORD` secret and run the Infrastructure workflow. It updates both the server and the app's connection string.

## Not set up (worth doing before real use)

- The connection string, including its password, is an app setting. Move it to Key Vault, or use Entra authentication with the app's managed identity.
- The database accepts connections from any Azure service. Use a private endpoint with VNet integration (S1 or higher).
- There's no Application Insights. The app exports OpenTelemetry when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
- The app runs on one instance, because SignalR keeps its connections in memory. Scaling out needs Azure SignalR Service or a Redis backplane.
