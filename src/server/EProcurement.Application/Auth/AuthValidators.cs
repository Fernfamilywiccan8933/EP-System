using FluentValidation;

namespace EProcurement.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleFor(request => request.Password).NotEmpty().MaximumLength(256);
    }
}

public sealed class SelectEntityContextRequestValidator : AbstractValidator<SelectEntityContextRequest>
{
    public SelectEntityContextRequestValidator()
    {
        RuleFor(request => request.GovernmentEntityId).NotEmpty();
    }
}

public sealed class SelectSupplierContextRequestValidator : AbstractValidator<SelectSupplierContextRequest>
{
    public SelectSupplierContextRequestValidator()
    {
        RuleFor(request => request.SupplierId).NotEmpty();
    }
}
