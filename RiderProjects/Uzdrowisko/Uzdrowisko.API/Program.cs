using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Uzdrowisko.API.DataSeeders;
using Microsoft.OpenApi.Models;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities.Abstractions;
using Uzdrowisko.Infrastructure.DataBase.Services;
using Algorithm; 
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddMemoryCache();

builder.Services.AddHttpClient("Spoonacular", client =>
{
    client.BaseAddress = new Uri("https://api.spoonacular.com/recipes/");
});

builder.Services.AddHttpClient("Translator", client =>
{
    client.BaseAddress = new Uri("https://api.mymemory.translated.net/");
});
builder.Services.AddDbContext<UzdrowiskoDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<Scheduler>(sp => new Scheduler(15,20,480,960));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

var jwtKey = builder.Configuration["Jwt:Key"] 
    ?? throw new InvalidOperationException("Brak skonfigurowanego klucza 'Jwt:Key' w appsettings.json.");

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = ClaimTypes.Role 
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Wklej sam token JWT (bez dopisku 'Bearer')",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT"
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
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var dbContext = services.GetRequiredService<UzdrowiskoDbContext>();
        var logger = services.GetRequiredService<ILogger<Program>>();
        var passwordService = services.GetRequiredService<IPasswordService>();
        await dbContext.Database.MigrateAsync();

        await RolesSeeder.SeedAsync(dbContext, logger);
        await TreatmentSeeder.SeedAsync(dbContext, logger);
        await EmployeeSeeder.SeedAsync(dbContext, logger,passwordService);
        await PatientsSeeder.SeedAsync(dbContext, logger, passwordService);
        await RoomsSeeder.SeedAsync(dbContext, logger);
        // await StaysSeeder.SeedAsync(dbContext, logger);
        // await AppointmentsSeeder.SeedAsync(dbContext, logger);

        
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Wystąpił błąd podczas zasilania bazy danych zabiegami.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();