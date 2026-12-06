using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Plates.Api.Accounts;
using Plates.Api.Admin;
using Plates.Api.Catalogue;
using Plates.Api.Clients;
using Plates.Api.Data;
using Plates.Api.Demo;
using Plates.Api.Gyms;
using Plates.Api.Invitations;
using Plates.Api.Programs;
using Plates.Api.Workouts;
using Plates.Engine;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
});
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(TimeProvider.System);

// One registration line per Progression scheme (design document section 4). The engine gets the DI clock, so a
// replaced TimeProvider (tests) applies to the workout date check too.
builder.Services.AddSingleton<IProgressionScheme, DoubleProgressionScheme>();
builder.Services.AddSingleton<IProgressionScheme, TopSetBackOffScheme>();
builder.Services.AddSingleton(services => new ProgressionEngine(
    services.GetRequiredService<IEnumerable<IProgressionScheme>>(), services.GetRequiredService<TimeProvider>()));

builder.Services.AddDbContext<PlatesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Plates")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(services =>
    GymContext.FromPrincipal(services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User));

builder.Services.AddIdentityCore<User>(options =>
    {
        // One password rule, checked with a Lithuanian text by the endpoints; Identity's own check is only a backstop.
        options.Password.RequiredLength = User.MinPasswordLength;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        // The user name is the email, validated by the endpoints; any character a valid address may hold is allowed.
        // RequireUniqueEmail stays off: email uniqueness is the unique user name index.
        options.User.AllowedUserNameCharacters = "";
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<PlatesDbContext>();

builder.Services.AddOptions<JwtSettings>()
    .BindConfiguration(JwtSettings.Section)
    .Validate(
        jwt => jwt.SigningKey.Length >= JwtSettings.MinSigningKeyLength,
        $"Jwt:SigningKey must be set (user secrets or environment) and at least {JwtSettings.MinSigningKeyLength} characters long.")
    .ValidateOnStart();
builder.Services.AddSingleton<TokenIssuer>();

builder.Services.AddOptions<InvitationSettings>()
    .BindConfiguration(InvitationSettings.Section)
    .Validate(
        invitations => Uri.TryCreate(invitations.BaseUrl, UriKind.Absolute, out _),
        "Invitations:BaseUrl must be an absolute URL (the Angular client's address).")
    .ValidateOnStart();
builder.Services.AddSingleton<InvitationIssuer>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, settings) =>
    {
        var jwt = settings.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SecurityKey,
            NameClaimType = JwtClaims.Name,
            RoleClaimType = JwtClaims.Role,
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<PlatesDbContext>().Database.MigrateAsync();
}

await app.Services.EnsurePlatformAdminAsync();
await app.Services.SeedDemoDataAsync();

app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapAccountEndpoints();
app.MapAdminEndpoints();
app.MapInvitationEndpoints();
app.MapGymEndpoints();
app.MapCatalogueEndpoints();
app.MapProgramEndpoints();
app.MapAssignmentEndpoints();
app.MapWorkoutEndpoints();
app.MapClientEndpoints();

app.Run();
