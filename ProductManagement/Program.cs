using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Common.Mapping;
using ProductManagement.Common.Middleware;
using ProductManagement.Data;
using ProductManagement.Features.Products;
using ProductManagement.Features.Products.DTOs;
using ProductManagement.Validators;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration)
        .WriteTo.Console());

// Add services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Entity Framework
builder.Services.AddDbContext<ApplicationContext>(options =>
    options.UseInMemoryDatabase("ProductManagementDb"));

// AutoMapper - Register both profiles
builder.Services.AddAutoMapper(typeof(AdvancedProductMappingProfile));

// Memory Cache
builder.Services.AddMemoryCache();

// FluentValidation
builder.Services.AddValidatorsFromAssemblyContaining<CreateProductProfileValidator>();
builder.Services.AddScoped<IValidator<CreateProductProfileRequest>, CreateProductProfileValidator>();

// Handlers
builder.Services.AddScoped<CreateProductHandler>();

var app = builder.Build();

// Configure pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Add correlation middleware
app.UseMiddleware<CorrelationMiddleware>();

// Map endpoints
app.MapPost("/products", async (CreateProductProfileRequest request, CreateProductHandler handler, CancellationToken ct) =>
    await handler.HandleAsync(request, ct))
    .WithName("CreateProduct");

app.Run();

