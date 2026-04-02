using System.Text;
using CryptoTracker.Api.Data;
using CryptoTracker.Api.Helpers;
using CryptoTracker.Api.Hubs;
using CryptoTracker.Api.Options;
using CryptoTracker.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 🔌 DB
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ======================= OPTIONS =======================
builder.Services.Configure<MonitoringOptions>(
    builder.Configuration.GetSection("Monitoring"));

// 🔐 JWT Service
builder.Services.AddScoped<JwtService>();

// 🔐 AUTHENTICATION
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var key = Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]);

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = new SymmetricSecurityKey(key)
        };
        
        // 🔥 важно для SignalR
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];

                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments("/hubs/notifications"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

// ======================= SIGNALR =======================
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, UserIdProvider>();

// ======================= SERVICES =======================
builder.Services.AddHttpClient<JupiterPriceService>();
builder.Services.AddHttpClient<MexcPriceService>();

builder.Services.AddSingleton<SpreadCalculator>();
builder.Services.AddScoped<NotificationService>();

builder.Services.AddHostedService<PriceMonitorService>();

// Controllers
builder.Services.AddControllers();

// Swagger + JWT support
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставь токен: Bearer {your JWT}"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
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
            new string[] {}
        }
    });
});
builder.Services.AddSingleton<TradeCalculator>();

var app = builder.Build();

// Swagger
// ======================= MIDDLEWARE =======================
app.UseSwagger();
app.UseSwaggerUI();

// Middleware
app.UseHttpsRedirection();

app.UseAuthentication(); // 🔥 ОБЯЗАТЕЛЬНО ПЕРЕД Authorization
app.UseAuthorization();

// ======================= ROUTES =======================
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();