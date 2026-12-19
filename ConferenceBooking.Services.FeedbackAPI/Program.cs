using AutoMapper;
using ConferenceBooking.Services.FeedbackAPI;
using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Extensions;
using ConferenceBooking.Services.FeedbackAPI.Service;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using ConferenceBooking.Services.FeedbackAPI.Services;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

builder.Services.AddDbContext<ApplicationDbContext>(Options => Options.UseSqlServer(
    builder.Configuration.GetConnectionString("DefaultConnection")
    ));
IMapper mapper = MappingConfig.RegisterMaps().CreateMapper();
builder.Services.AddSingleton(mapper);
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IFeedbackConfigurationService, FeedbackConfigurationService>();
builder.Services.AddScoped<IFeedbackMonitorAllocationService, FeedbackMonitorAllocationService>();
builder.Services.AddScoped<IFeedbackAPIService, FeedbackAPIService>();
builder.Services.AddHostedService<FeedbackAllocationExpiryWorker>();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(option =>
{
    option.AddSecurityDefinition(name: JwtBearerDefaults.AuthenticationScheme, securityScheme: new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter the Bearer Authorization string as following: `Bearer Generated-JWT-Token`",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    option.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference=new OpenApiReference
                {
                    Type=ReferenceType.SecurityScheme,
                    Id=JwtBearerDefaults.AuthenticationScheme
                }
            }, new string[]{}
        }
    });
});


builder.Services.AddAuthorization(options =>
{
    // Feedback module administrator
    options.AddPolicy("FeedbackAdmin", policy =>
        policy.RequireRole("AdminF"));

    // Feedback module sub-administrator
    options.AddPolicy("FeedbackSubAdmin", policy =>
        policy.RequireRole("SubAdminF"));

    // Both roles can access common Feedback functions
    options.AddPolicy("FeedbackAccess", policy =>
        policy.RequireRole("AdminF", "SubAdminF"));

    options.AddPolicy("AuthenticatedUser", policy =>
    policy.RequireAuthenticatedUser());
});


builder.AddAppAuthentication();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
