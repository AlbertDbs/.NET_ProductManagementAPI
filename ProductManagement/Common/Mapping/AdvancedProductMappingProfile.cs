using AutoMapper;
using ProductManagement.Features.Products;
using ProductManagement.Features.Products.DTOs;

namespace ProductManagement.Common.Mapping;

public class AdvancedProductMappingProfile : Profile
{
    public AdvancedProductMappingProfile()
    {
        // Map CreateProductProfileRequest to Product
        CreateMap<CreateProductProfileRequest, Product>()
            .ForMember(dest => dest.Id, opt => opt.MapFrom(src => Guid.NewGuid()))
            .ForMember(dest => dest.CreatedAt, opt => opt.MapFrom(src => DateTime.UtcNow))
            .ForMember(dest => dest.IsAvailable, opt => opt.Ignore()) // Calculated property
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.Price, opt => opt.MapFrom<ConditionalPriceResolver>())
            .ForMember(dest => dest.ImageUrl, opt => opt.MapFrom<ConditionalImageUrlResolver>());

        // Map Product to ProductProfileDto
        CreateMap<Product, ProductProfileDto>()
            .ForMember(dest => dest.CategoryDisplayName, opt => opt.MapFrom<CategoryDisplayResolver>())
            .ForMember(dest => dest.FormattedPrice, opt => opt.MapFrom<PriceFormatterResolver>())
            .ForMember(dest => dest.ProductAge, opt => opt.MapFrom<ProductAgeResolver>())
            .ForMember(dest => dest.BrandInitials, opt => opt.MapFrom<BrandInitialsResolver>())
            .ForMember(dest => dest.AvailabilityStatus, opt => opt.MapFrom<AvailabilityStatusResolver>());
    }
}

// Custom Value Resolvers
public class CategoryDisplayResolver : IValueResolver<Product, ProductProfileDto, string>
{
    public string Resolve(Product source, ProductProfileDto destination, string destMember, ResolutionContext context)
    {
        return source.Category switch
        {
            ProductCategory.Electronics => "Electronics & Technology",
            ProductCategory.Clothing => "Clothing & Fashion",
            ProductCategory.Books => "Books & Media",
            ProductCategory.Home => "Home & Garden",
            _ => "Uncategorized"
        };
    }
}

public class PriceFormatterResolver : IValueResolver<Product, ProductProfileDto, string>
{
    public string Resolve(Product source, ProductProfileDto destination, string destMember, ResolutionContext context)
    {
        return source.Price.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
    }
}

public class ProductAgeResolver : IValueResolver<Product, ProductProfileDto, string>
{
    public string Resolve(Product source, ProductProfileDto destination, string destMember, ResolutionContext context)
    {
        var daysSinceRelease = (DateTime.UtcNow - source.ReleaseDate).Days;

        return daysSinceRelease switch
        {
            < 30 => "New Release",
            < 365 => $"{daysSinceRelease / 30} months old",
            < 1825 => $"{daysSinceRelease / 365} years old",
            _ => "Classic"
        };
    }
}

public class BrandInitialsResolver : IValueResolver<Product, ProductProfileDto, string>
{
    public string Resolve(Product source, ProductProfileDto destination, string destMember, ResolutionContext context)
    {
        if (string.IsNullOrWhiteSpace(source.Brand))
            return "?";

        var words = source.Brand.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return words.Length switch
        {
            0 => "?",
            1 => words[0][0].ToString().ToUpper(),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpper()
        };
    }
}

public class AvailabilityStatusResolver : IValueResolver<Product, ProductProfileDto, string>
{
    public string Resolve(Product source, ProductProfileDto destination, string destMember, ResolutionContext context)
    {
        if (!source.IsAvailable)
            return "Out of Stock";

        return source.StockQuantity switch
        {
            0 => "Unavailable",
            1 => "Last Item",
            <= 5 => "Limited Stock",
            _ => "In Stock"
        };
    }
}

// Conditional mapping resolvers for Task 1.2
public class ConditionalImageUrlResolver : IValueResolver<CreateProductProfileRequest, Product, string?>
{
    public string? Resolve(CreateProductProfileRequest source, Product destination, string? destMember, ResolutionContext context)
    {
        // Return null for Home category (content filtering)
        if (source.Category == ProductCategory.Home)
            return null;

        // Return actual URL for Electronics, Clothing, Books categories
        return source.ImageUrl;
    }
}

public class ConditionalPriceResolver : IValueResolver<CreateProductProfileRequest, Product, decimal>
{
    public decimal Resolve(CreateProductProfileRequest source, Product destination, decimal destMember, ResolutionContext context)
    {
        // Apply 10% discount for Home category
        if (source.Category == ProductCategory.Home)
            return source.Price * 0.9m;

        // Return actual price for all other categories
        return source.Price;
    }
}
