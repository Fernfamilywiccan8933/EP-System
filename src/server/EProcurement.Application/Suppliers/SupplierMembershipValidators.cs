using FluentValidation;

namespace EProcurement.Application.Suppliers;

public sealed class CreateSupplierMembershipRequestValidator : AbstractValidator<CreateSupplierMembershipRequest>
{
    public CreateSupplierMembershipRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleForEach(request => request.Roles).NotEmpty().MaximumLength(64).When(request => request.Roles is not null);
    }
}
