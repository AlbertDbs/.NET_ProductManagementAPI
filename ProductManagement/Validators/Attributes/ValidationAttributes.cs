using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using ProductManagement.Features.Products;

namespace ProductManagement.Validators.Attributes;

public class ValidSKUAttribute : ValidationAttribute, IClientModelValidator
{
    public override bool IsValid(object? value)
    {
        if (value is not string sku)
            return false;

        // Remove spaces before validation
        sku = sku.Replace(" ", "");

        // SKU format: alphanumeric with hyphens, 5-20 characters
        if (sku.Length < 5 || sku.Length > 20)
            return false;

        return sku.All(c => char.IsLetterOrDigit(c) || c == '-');
    }

    public override string FormatErrorMessage(string name)
    {
        return $"{name} must be 5-20 characters long and contain only letters, numbers, and hyphens.";
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.Add("data-val", "true");
        context.Attributes.Add("data-val-validsku", FormatErrorMessage(context.ModelMetadata.DisplayName ?? "SKU"));
    }
}

public class ProductCategoryAttribute : ValidationAttribute
{
    private readonly ProductCategory[] _allowedCategories;

    public ProductCategoryAttribute(params ProductCategory[] allowedCategories)
    {
        _allowedCategories = allowedCategories;
    }

    public override bool IsValid(object? value)
    {
        if (value is not ProductCategory category)
            return false;

        return _allowedCategories.Contains(category);
    }

    public override string FormatErrorMessage(string name)
    {
        var allowedNames = string.Join(", ", _allowedCategories.Select(c => c.ToString()));
        return $"{name} must be one of: {allowedNames}";
    }
}

public class PriceRangeAttribute : ValidationAttribute
{
    private readonly decimal _minPrice;
    private readonly decimal _maxPrice;

    public PriceRangeAttribute(double minPrice, double maxPrice)
    {
        _minPrice = (decimal)minPrice;
        _maxPrice = (decimal)maxPrice;
    }

    public override bool IsValid(object? value)
    {
        if (value is not decimal price)
            return false;

        return price >= _minPrice && price <= _maxPrice;
    }

    public override string FormatErrorMessage(string name)
    {
        return $"{name} must be between {_minPrice:C2} and {_maxPrice:C2}";
    }
}
