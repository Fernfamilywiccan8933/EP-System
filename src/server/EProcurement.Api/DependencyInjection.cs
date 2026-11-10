using System.Text;
using System.Threading.RateLimiting;
using EProcurement.Api.Auth;
using EProcurement.Api.Authorization;
using EProcurement.Api.Errors;
using EProcurement.Api.Http;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace EProcurement.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IRequestContext, HttpRequestContext>();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails();
        var signingKey = new JwtSigningKey(JwtSigningKey.Resolve(configuration, environment.IsDevelopment()));
        services.AddSingleton(signingKey);
        services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
        services.AddSingleton<LoginAccountLimiter>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, AnyPermissionAuthorizationHandler>();

        var issuer = configuration["Auth:Issuer"] ?? "eprocurement";
        var audience = configuration["Auth:Audience"] ?? "eprocurement-api";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = issuer,
                    ValidAudience = audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey.Value)),
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = "sub",
                };
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        if (!context.Response.HasStarted)
                        {
                            await Results.Problem(title: "Unauthorized", statusCode: StatusCodes.Status401Unauthorized)
                                .ExecuteAsync(context.HttpContext);
                        }
                    },
                };
            });

        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        });

        services.AddAuthorization(options =>
        {
            foreach (var permission in PermissionNames.All)
            {
                options.AddPolicy(permission, policy => policy.Requirements.Add(new PermissionRequirement(permission)));
            }

            options.AddPolicy(AuthorizationPolicies.PlatformEntitiesRead, policy =>
                policy.Requirements.Add(new AnyPermissionRequirement(
                    PermissionNames.PlatformEntitiesCreate,
                    PermissionNames.PlatformEntitiesSuspend,
                    PermissionNames.PlatformEntitiesConfigure)));
        });

        var loginPermit = Math.Max(1, configuration.GetValue("Auth:LoginPermitLimit", 20));
        var loginWindow = Math.Max(1, configuration.GetValue("Auth:LoginWindowSeconds", 60));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("login", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    $"login:{httpContext.Connection.RemoteIpAddress}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = loginPermit,
                        Window = TimeSpan.FromSeconds(loginWindow),
                        QueueLimit = 0,
                    }));
            options.AddPolicy("refresh", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    $"refresh:{httpContext.Connection.RemoteIpAddress}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        var origins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (origins.Length > 0)
        {
            services.AddCors(options =>
                options.AddPolicy("spa", policy =>
                    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
        }

        services.AddControllers();
        return services;
    }
}
