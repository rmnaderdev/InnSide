// InnSide's Azure resources (docs/MVP-PLAN.md, Phase 7): one App Service running InnSide.Web, and
// a PostgreSQL Flexible Server holding its database. Deploy into an existing resource group:
//   az deployment group create -g <group> --name innside --parameters infra/main.bicepparam
// See docs/DEPLOY.md.

targetScope = 'resourceGroup'

@description('Azure region for every resource. Defaults to the resource group\'s.')
param location string = resourceGroup().location

@description('Start of every resource name. A suffix from the resource group keeps the names globally unique.')
@minLength(3)
@maxLength(12)
param namePrefix string = 'innside'

@description('ASP.NET Core environment. "Demo" seeds the demo hotel\'s staff and history.')
@allowed([
  'Demo'
  'Production'
])
param aspNetCoreEnvironment string = 'Demo'

@description('Shows the sign-in page\'s demo accounts and the manager\'s "Reset demo data".')
param demoEnabled bool = true

@description('PostgreSQL major version.')
param postgresVersion string = '17'

@description('Administrator login for PostgreSQL. The app signs in with it.')
param postgresAdminLogin string = 'innsideadmin'

@description('Administrator password for PostgreSQL.')
@secure()
param postgresAdminPassword string

var suffix = uniqueString(resourceGroup().id)
var databaseName = 'innsidedb'

// Smallest Burstable tier: plenty for a demo hotel.
resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${namePrefix}-db-${suffix}'
  location: location
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: postgresVersion
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: postgresAdminPassword
    authConfig: {
      activeDirectoryAuth: 'Disabled'
      passwordAuth: 'Enabled'
    }
    storage: {
      storageSizeGB: 32
      autoGrow: 'Disabled'
    }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: {
      mode: 'Disabled'
    }
    network: {
      publicNetworkAccess: 'Enabled'
    }
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: databaseName
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
}

// 0.0.0.0 to 0.0.0.0 is Azure's rule for "allow Azure services", which includes App Service.
resource allowAzureServices 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = {
  parent: postgres
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// One B1 instance: SignalR keeps its connections in memory, so the app must not scale out.
resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: '${namePrefix}-plan-${suffix}'
  location: location
  kind: 'linux'
  sku: {
    name: 'B1'
    tier: 'Basic'
    capacity: 1
  }
  properties: {
    reserved: true
  }
}

resource web 'Microsoft.Web/sites@2024-04-01' = {
  name: '${namePrefix}-${suffix}'
  location: location
  kind: 'app,linux'
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|11.0'
      appCommandLine: 'dotnet InnSide.Web.dll'
      webSocketsEnabled: true
      alwaysOn: true
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      numberOfWorkers: 1
      appSettings: [
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: aspNetCoreEnvironment
        }
        {
          name: 'Demo__Enabled'
          value: string(demoEnabled)
        }
        {
          // InnSide.Web reads ConnectionStrings:innsidedb. It applies migrations and seeds on startup.
          name: 'ConnectionStrings__innsidedb'
          value: 'Host=${postgres.properties.fullyQualifiedDomainName};Database=${databaseName};Username=${postgresAdminLogin};Password=${postgresAdminPassword};SSL Mode=Require'
        }
      ]
    }
  }
  dependsOn: [
    database
    allowAzureServices
  ]
}

@description('The App Service the CD job deploys InnSide.Web to.')
output webAppName string = web.name

@description('Where the app is served. Build the MAUI app with -p:InnSideApiBaseUrl set to this.')
output webAppUrl string = 'https://${web.properties.defaultHostName}/'

output postgresServerName string = postgres.name
