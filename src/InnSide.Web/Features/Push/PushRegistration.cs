using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace InnSide.Web.Features.Push;

public static class PushRegistration
{
    /// <summary>Adds the push worker when there's a Firebase key. It needs the job queue, so <c>AddJobQueue</c> calls this.</summary>
    public static void AddPush(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(PushOptions.SectionName);
        builder.Services.Configure<PushOptions>(section);
        if (section.Get<PushOptions>() is not { Enabled: true } options)
        {
            return;
        }

        // Its own registration so tests can swap in a fake Firebase.
        builder.Services.AddSingleton(_ => new AppOptions
        {
            Credential = CredentialFactory.FromJson<ServiceAccountCredential>(options.ServiceAccountJson).ToGoogleCredential(),
        });
        // Firebase keeps its apps in a static list, so give each host (tests start several) its own name.
        builder.Services.AddSingleton(services => FirebaseMessaging.GetMessaging(
            FirebaseApp.Create(services.GetRequiredService<AppOptions>(), $"innside-{Guid.NewGuid()}")));
        builder.Services.AddHostedService<PushWorker>();
    }
}
