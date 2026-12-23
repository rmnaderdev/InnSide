var builder = DistributedApplication.CreateBuilder(args);

// The password parameter is generated once and kept in user secrets,
// so it keeps matching the persistent data volume across runs.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("innside-postgres-data")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithPgAdmin(pgAdmin => pgAdmin.WithLifetime(ContainerLifetime.Persistent));

var database = postgres.AddDatabase("innsidedb");

// Holds the BullMQ job queues. The volume keeps delayed jobs across restarts.
var redis = builder.AddRedis("redis")
    .WithDataVolume("innside-redis-data")
    .WithLifetime(ContainerLifetime.Persistent);

builder.AddDotnetProject("web", "../InnSide.Web/InnSide.Web.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(redis)
    .WaitFor(redis)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();
