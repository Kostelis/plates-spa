using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Plates.Api.Accounts;
using Plates.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
});
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<PlatesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Plates")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(services =>
    GymContext.FromPrincipal(services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User));

builder.Services.AddIdentityCore<User>()
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<PlatesDbContext>();

builder.Services.AddOptions<JwtSettings>()
    .BindConfiguration(JwtSettings.Section)
    .Validate(
        jwt => jwt.SigningKey.Length >= JwtSettings.MinSigningKeyLength,
        $"Jwt:SigningKey must be set (user secrets or environment) and at least {JwtSettings.MinSigningKeyLength} characters long.")
    .ValidateOnStart();
builder.Services.AddSingleton<TokenIssuer>();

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

app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapAccountEndpoints();

app.Run();
