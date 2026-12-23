# Deploying InnSide

InnSide runs on Azure as one App Service (`InnSide.Web`, which also serves the web app) and one PostgreSQL Flexible Server, with Application Insights for telemetry and logs. The AppHost is for local development only; it isn't deployed.

- **Infrastructure:** `infra/main.bicep`, deployed by the **Infrastructure** workflow (`.github/workflows/infra.yml`).
- **App:** the **Deploy** workflow (`.github/workflows/deploy.yml`) publishes `InnSide.Web` after **CI** (`.github/workflows/ci.yml`) passes on a push to `main`, or when run by hand.
- Both sign in to Azure with **OIDC** through the GitHub environment `production`, so there are no stored Azure credentials.

## What gets created

| Resource | Tier | About |
|---|---|---|
| App Service plan | Linux B1, 1 instance | ~$13/month |
| Web app `innside-<suffix>` | .NET 11, WebSockets on, HTTPS only | |
| PostgreSQL Flexible Server `innside-db-<suffix>` | Burstable B1ms, 32 GB | ~$15/month with storage |
| Database `innsidedb` | | |
| Log Analytics workspace `innside-logs-<suffix>` | Pay per GB, 30-day retention, 1 GB/day cap | Usually $0 at demo volume (first 5 GB a month free) |
| Application Insights `innside-ai-<suffix>` | Stores its data in the workspace | |

Roughly $30/month while it exists. Prices are approximate, so check the [pricing calculator](https://azure.microsoft.com/pricing/calculator/) for your region. Delete the resource group after the pitch to stop paying. The deploy identity sits in a separate group, `rg-innside-identity`, and costs nothing; delete that too when you're done for good.

The app runs with `ASPNETCORE_ENVIRONMENT=Demo` and `Demo__Enabled=true`. On first start it applies the migrations and seeds the demo hotel and its staff (password `Demo123!`).

## One-time setup

You need the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli), the [GitHub CLI](https://cli.github.com/), and rights to create resources and role assignments in your Azure subscription (Owner, or Contributor plus User Access Administrator).

### 1. Resource group

```bash
az login
az account set --subscription "<subscription name or id>"
az provider register --namespace Microsoft.Web
az provider register --namespace Microsoft.DBforPostgreSQL
az provider register --namespace Microsoft.OperationalInsights
az provider register --namespace Microsoft.Insights
az group create --name rg-innside --location eastus2
```

Pick a region that offers App Service with .NET 11 on Linux and PostgreSQL Flexible Server.

### 2. An identity GitHub Actions can sign in as

The identity is a user-assigned managed identity with a federated credential, so GitHub gets short-lived tokens, and only for jobs running in the `production` environment. It needs no app registration in Entra ID.

It lives in its own resource group. That way its Contributor role on `rg-innside` can't be used to add credentials to itself, and deleting `rg-innside` after the pitch leaves it in place.

```bash
az group create --name rg-innside-identity --location eastus2
az identity create --name id-innside-deploy --resource-group rg-innside-identity

az identity federated-credential create --name github-production \
  --identity-name id-innside-deploy --resource-group rg-innside-identity \
  --issuer https://token.actions.githubusercontent.com \
  --subject repo:rmnaderdev/InnSide:environment:production \
  --audiences api://AzureADTokenExchange

clientId=$(az identity show --name id-innside-deploy --resource-group rg-innside-identity --query clientId -o tsv)
principalId=$(az identity show --name id-innside-deploy --resource-group rg-innside-identity --query principalId -o tsv)

# Contributor on the app's resource group only: enough to deploy the Bicep and the app.
az role assignment create --assignee-object-id "$principalId" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "$(az group show --name rg-innside --query id -o tsv)"
```

If the repository moves or is renamed, update `subject`. A new role assignment can take a minute or two to apply, so if the first Infrastructure run fails with an authorization error, run it again.

### 3. GitHub environment, variables and secret

```bash
gh api -X PUT repos/rmnaderdev/InnSide/environments/production

gh variable set AZURE_CLIENT_ID       --env production --body "$clientId"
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

Push to `main`, or run **Actions → Deploy → Run workflow** on `main`. Once CI passes (or right away, when run by hand), the **Deploy** workflow publishes `InnSide.Web` and waits for the site to answer. The first start applies the migrations and seeds the demo. The `production` environment page links to the site.

## After that

- **Every push to `main`** that touches code deploys the app after the tests pass. Pushes that only touch docs or Markdown skip CI, and so skip the deploy.
- **Which commit is live:** the sign-in page and the desktop side nav show its short SHA (or version string if no sha exists); `/api/version` returns the full one. The Deploy run fails if the site doesn't report the commit it deployed within 3 minutes.
- **Changes under `infra/`** redeploy the infrastructure when they reach `main`. Pull requests that touch `infra/` only validate the template.
- **Before the pitch:** see the demo script in [MVP-PLAN.md](MVP-PLAN.md#demo-script-about-2-minutes).
- **The Android app:** build it against the site:
  ```bash
  dotnet build src/InnSide.Maui -t:Run -f net11.0-android -p:InnSideApiBaseUrl=https://innside-<suffix>.azurewebsites.net/
  ```

## Android APK

The **Android** workflow (`.github/workflows/android.yml`) builds a signed APK after CI passes on `main`, or when run by hand, and publishes it as the [android-latest](https://github.com/rmnaderdev/InnSide/releases/tag/android-latest) prerelease.

It needs a signing key, created once. Run this in PowerShell; `keytool` comes with any JDK:

```powershell
keytool -genkeypair -keystore "$HOME\innside-release.keystore" -alias innside -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=InnSide"
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\innside-release.keystore")) | gh secret set ANDROID_KEYSTORE_BASE64
gh secret set ANDROID_KEYSTORE_PASSWORD
```

- Back up the keystore and its password outside the repo. With a different key, phones have to uninstall the app before they can update.
- The app can't answer a proxy's Basic auth prompt, so `/api` and `/hubs` must be reachable without one.

## Push notifications

Optional: without these steps everything else works. You need a [Firebase](https://console.firebase.google.com/) project with an Android app named `com.innside.app`.

1. **The app.** Download `google-services.json` to `src/InnSide.Maui/` for local builds, and give it to the Android workflow (PowerShell):
   ```powershell
   Get-Content -Raw src/InnSide.Maui/google-services.json | gh secret set GOOGLE_SERVICES_JSON
   ```
2. **The server.** In **Project settings → Service accounts**, generate a private key. Anyone who has it can send notifications to your users, so keep it out of the repo. On the Swarm server:
   ```bash
   docker secret create innside_firebase_key firebase-key.json && rm firebase-key.json
   ```
   Then uncomment the two `innside_firebase_key` blocks in `deploy/stack.yml` and update the stack. To run locally with push, set `Push__ServiceAccountJson` to the file's contents.
3. **Check it.** Sign in on a phone as `jordan` and allow notifications, then close the app from the recent apps list. Send an urgent request as `alex` and don't claim it. (Force stop in Android's settings blocks notifications until the app is opened again.)

## Telemetry and logs

- **Application Insights** (`innside-ai-<suffix>` in the portal) gets the app's OpenTelemetry traces, metrics and logs: incoming requests, database queries, outgoing HTTP calls, exceptions and `ILogger` output. The app sends them only when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set, which the Bicep does on the App Service. Locally, the Aspire dashboard shows the same data.
- **App Service's own logs** (HTTP requests, the console's stdout/stderr, and platform events such as restarts) go to the same workspace. Query them under **Logs** in the workspace or in Application Insights, for example `AppServiceConsoleLogs | order by TimeGenerated desc`. They can show up a few minutes late.
- Past the 1 GB daily cap, the workspace stops collecting until the next day.

## Troubleshooting

- **The site doesn't start, or the deploy's last step times out.** Watch the log with `az webapp log tail -g rg-innside -n innside-<suffix>`, or query `AppServiceConsoleLogs` in the workspace (see above).
  - If App Service doesn't offer `DOTNETCORE|11.0` in your region yet, publish self-contained instead: add `--self-contained -r linux-x64` to the deploy job's `dotnet publish`.
  - A database connection error usually means the server is still being created, or the `AllowAzureServices` firewall rule is missing.
- **`azure/login` fails with "no matching federated identity".** The credential's `subject` must match the repository and the environment name, `production`, exactly. Check it with `az identity federated-credential list --identity-name id-innside-deploy -g rg-innside-identity`.
- **A deploy fails with "AuthorizationFailed".** The identity's role assignment hasn't applied yet (wait a minute and re-run), or it's missing: list it with `az role assignment list --scope "$(az group show -n rg-innside --query id -o tsv)"`.
- **Changing the database password.** Update the `POSTGRES_ADMIN_PASSWORD` secret and run the Infrastructure workflow. It updates both the server and the app's connection string.

## Not set up (worth doing before real use)

- Azure has no Redis, so alerts about unclaimed urgent requests are off there. To turn them on, set `ConnectionStrings__redis` on the web app. `deploy/stack.yml` (Docker Swarm) includes Redis.
- The connection string, including its password, is an app setting. Move it to Key Vault, or use Entra authentication with the app's managed identity.
- The database accepts connections from any Azure service. Use a private endpoint with VNet integration (S1 or higher).
- The app runs on one instance, because SignalR keeps its connections in memory. Scaling out needs Azure SignalR Service or a Redis backplane.
