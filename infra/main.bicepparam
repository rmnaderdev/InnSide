using 'main.bicep'

// Everything else uses the defaults in main.bicep. The password comes from the environment, so it
// never lands in the repo: the Infrastructure workflow sets it from the POSTGRES_ADMIN_PASSWORD secret.
param postgresAdminPassword = readEnvironmentVariable('POSTGRES_ADMIN_PASSWORD')
