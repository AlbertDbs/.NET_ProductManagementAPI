using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Data;
using ProductManagement.Features.Products;
using ProductManagement.Features.Products.DTOs;
using ProductManagement.Common.Logging;

namespace ProductManagement.Validators;

public class CreateProductProfileValidator : AbstractValidator<CreateProductProfileRequest>
{
    private readonly ApplicationContext _context;
    private readonly ILogger<CreateProductProfileValidator> _logger;

    // Inappropriate words list
    private static readonly string[] InappropriateWords = 
    { 
        "inappropriate", "offensive", "bad", "terrible", "awful", "prohibited"
    };

    // Technology keywords for Electronics validation
    private static readonly string[] TechnologyKeywords = 
    {
        "tech", "digital", "electronic", "smart", "wireless", "bluetooth", "wifi",
        "computer", "phone", "tablet", "laptop", "processor", "memory", "storage"
    };

    // Restricted words for Home products
    private static readonly string[] HomeRestrictedWords = 
    {
        "weapon", "dangerous", "toxic", "hazardous", "flammable"
    };

    public CreateProductProfileValidator(ApplicationContext context, ILogger<CreateProductProfileValidator> logger)
    {
        _context = context;
        _logger = logger;

        // Name Validation Rules
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required")
            .Length(1, 200).WithMessage("Product name must be between 1 and 200 characters")
            .Must(BeValidName).WithMessage("Product name contains inappropriate content");

        // Name uniqueness validation at object level
        RuleFor(x => x)
            .MustAsync(async (request, cancellationToken) => await BeUniqueName(request, request.Name, cancellationToken))
            .WithMessage("A product with this name already exists for this brand")
            .WithName("Name");

        // Brand Validation Rules
        RuleFor(x => x.Brand)
            .NotEmpty().WithMessage("Brand is required")
            .Length(2, 100).WithMessage("Brand must be between 2 and 100 characters")
            .Must(BeValidBrandName).WithMessage("Brand contains invalid characters");

        // SKU Validation Rules
        RuleFor(x => x.SKU)
            .NotEmpty().WithMessage("SKU is required")
            .Must(BeValidSKU).WithMessage("SKU must be 5-20 characters with letters, numbers, and hyphens only")
            .MustAsync(BeUniqueSKU).WithMessage("SKU already exists");

        // Category Validation Rules
        RuleFor(x => x.Category)
            .IsInEnum().WithMessage("Invalid product category");

        // Price Validation Rules
        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Price must be greater than 0")
            .LessThan(10000).WithMessage("Price must be less than $10,000");

        // ReleaseDate Validation Rules
        RuleFor(x => x.ReleaseDate)
            .LessThanOrEqualTo(DateTime.UtcNow).WithMessage("Release date cannot be in the future")
            .GreaterThan(new DateTime(1900, 1, 1)).WithMessage("Release date cannot be before 1900");

        // StockQuantity Validation Rules
        RuleFor(x => x.StockQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Stock quantity cannot be negative")
            .LessThanOrEqualTo(100000).WithMessage("Stock quantity cannot exceed 100,000");

        // ImageUrl Validation Rules
        RuleFor(x => x.ImageUrl)
            .Must(BeValidImageUrl).WithMessage("Invalid image URL format")
            .When(x => !string.IsNullOrEmpty(x.ImageUrl));

        // Business Rules Validation
        RuleFor(x => x)
            .MustAsync(PassBusinessRules).WithMessage("Product does not meet business requirements");

        // Conditional Electronics validation
        When(x => x.Category == ProductCategory.Electronics, () =>
        {
            RuleFor(x => x.Price)
                .GreaterThanOrEqualTo(50).WithMessage("Electronics products must cost at least $50.00");
            
            RuleFor(x => x.Name)
                .Must(ContainTechnologyKeywords).WithMessage("Electronics products must contain technology-related keywords");
            
            RuleFor(x => x.ReleaseDate)
                .GreaterThan(DateTime.UtcNow.AddYears(-5)).WithMessage("Electronics must be released within the last 5 years");
        });

        // Conditional Home validation
        When(x => x.Category == ProductCategory.Home, () =>
        {
            RuleFor(x => x.Price)
                .LessThanOrEqualTo(200).WithMessage("Home products cannot exceed $200.00");
            
            RuleFor(x => x.Name)
                .Must(BeAppropriateForHome).WithMessage("Home product name contains restricted content");
        });

        // Conditional Clothing validation
        When(x => x.Category == ProductCategory.Clothing, () =>
        {
            RuleFor(x => x.Brand)
                .Length(3, 100).WithMessage("Clothing brand must be at least 3 characters");
        });

        // Cross-field validation
        RuleFor(x => x)
            .Must(ValidateExpensiveProductStock).WithMessage("Expensive products (>$100) must have limited stock (≤20 units)");
    }

    private bool BeValidName(string name)
    {
        return !InappropriateWords.Any(word => 
            name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool> BeUniqueName(CreateProductProfileRequest request, string name, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Checking name uniqueness for Name: {Name}, Brand: {Brand}", name, request.Brand);
        
        var exists = await _context.Products
            .AnyAsync(p => p.Name.ToLower() == name.ToLower() && p.Brand.ToLower() == request.Brand.ToLower(), 
                cancellationToken);
        
        return !exists;
    }

    private bool BeValidBrandName(string brand)
    {
        // Only letters, spaces, hyphens, apostrophes, dots, numbers
        return brand.All(c => char.IsLetter(c) || char.IsDigit(c) || 
            c == ' ' || c == '-' || c == '\'' || c == '.');
    }

    private bool BeValidSKU(string sku)
    {
        if (string.IsNullOrEmpty(sku)) return false;
        
        // Remove spaces and validate format
        sku = sku.Replace(" ", "");
        
        return sku.Length >= 5 && sku.Length <= 20 && 
               sku.All(c => char.IsLetterOrDigit(c) || c == '-');
    }

    private async Task<bool> BeUniqueSKU(string sku, CancellationToken cancellationToken)
    {
        _logger.LogInformation(LogEvents.SKUValidationPerformed, "Checking SKU uniqueness for: {SKU}", sku);
        
        var exists = await _context.Products
            .AnyAsync(p => p.SKU == sku, cancellationToken);
        
        return !exists;
    }

    private bool BeValidImageUrl(string? imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl)) return true;
        
        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
            return false;
        
        if (uri.Scheme != "http" && uri.Scheme != "https")
            return false;
        
        var validExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        return validExtensions.Any(ext => uri.AbsolutePath.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool> PassBusinessRules(CreateProductProfileRequest request, CancellationToken cancellationToken)
    {
        // Rule 1: Daily product addition limit check (max 500 per day)
        var todayCount = await _context.Products
            .CountAsync(p => p.CreatedAt.Date == DateTime.UtcNow.Date, cancellationToken);
        if (todayCount >= 500)
        {
            _logger.LogWarning("Daily product creation limit reached: {Count}/500", todayCount);
            return false;
        }

        // Rule 2: Electronics minimum price check ($50.00) - handled in conditional validation
        
        // Rule 3: Home product content restrictions - handled in conditional validation
        
        // Rule 4: High-value product stock limit (>$500 = max 10 stock)
        if (request.Price > 500 && request.StockQuantity > 10)
        {
            _logger.LogWarning("High-value product stock limit exceeded: Price {Price}, Stock {Stock}", 
                request.Price, request.StockQuantity);
            return false;
        }

        return true;
    }

    private bool ContainTechnologyKeywords(string name)
    {
        return TechnologyKeywords.Any(keyword => 
            name.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private bool BeAppropriateForHome(string name)
    {
        return !HomeRestrictedWords.Any(word => 
            name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    private bool ValidateExpensiveProductStock(CreateProductProfileRequest request)
    {
        if (request.Price > 100 && request.StockQuantity > 20)
        {
            return false;
        }
        return true;
    }
}
