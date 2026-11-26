using HiveGame.BusinessLogic.Factories;
using HiveGame.BusinessLogic.Repositories;
using HiveGame.BusinessLogic.Services;
using HiveGame.BusinessLogic.Utils;
using HiveGame.Hubs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.OpenApi.Models;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using HiveGame.Managers;
using HiveGame.Handlers;
using log4net;
using Microsoft.AspNetCore.SignalR;
using HiveGame.DataAccess.Repositories;
using HiveGame.DataAccess.Context;
using HiveGame.Utils;

var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Services.AddLogging(
    x => x.AddLog4Net()
);

// Add services to the container
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Version = "v1",
        Title = "Sneaker API",
        Description = "API for retrieving sneakers"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter token JWT in format: Bearer {your token}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
builder.Services.AddSignalR(options =>
{
    options.AddFilter<HubFilter>();
});
// Register application services
builder.Services.AddTransient<IHiveGameService, HiveGameService>();
builder.Services.AddTransient<IMatchmakingService, MatchmakingService>();

// Register repositories
builder.Services.AddSingleton<IMatchmakingRepository, MatchmakingRepository>();
builder.Services.AddSingleton<IGameRepository, GameRepository>();

// Register factories
builder.Services.AddTransient<IInsectFactory, InsectFactory>();
builder.Services.AddTransient<IGameFactory, GameFactory>();

// Register utilities
builder.Services.AddTransient<ITokenUtils, TokenUtils>();
builder.Services.AddTransient<IHiveMoveValidator, HiveMoveValidator>();
builder.Services.AddSingleton<IConnectionManager, ConnectionManager>();
builder.Services.AddSingleton<IGameActionsResponseHandler, GameActionsResponseHandler>();
builder.Services.AddTransient<IGameConverter, GameConverter>();

//Other
builder.Services.AddSingleton<PendingPlayersWatcher>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<PendingPlayersWatcher>());

// Database context
builder.Services.Configure<DatabaseSettings>(
    builder.Configuration.GetSection("DatabaseSettings"));

builder.Services.AddSingleton<MongoDBContext>();

// Configure JWT authentication
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                builder.Configuration["Jwt:AuthKey"] ?? throw new Exception("Auth key not found")))
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/matchmakinghub"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

// Configure routing to use lowercase URLs
builder.Services.AddRouting(options =>
{
    options.LowercaseUrls = true;
    options.LowercaseQueryStrings = false;
});


var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Sneaker API V1");
    c.RoutePrefix = "swagger";
});

var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".data"] = "application/octet-stream";
contentTypeProvider.Mappings[".wasm"] = "application/wasm";
contentTypeProvider.Mappings[".br"] = "application/octet-stream";
contentTypeProvider.Mappings[".gz"] = "application/octet-stream";

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider,
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.ContentEncoding = "br";
        }
        else if (ctx.File.Name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.ContentEncoding = "gzip";
        }
    }
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<GameHub>("/matchmakinghub");

app.Run();
