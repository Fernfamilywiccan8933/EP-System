using FluentValidation;

namespace EProcurement.Application.Entities;

public sealed class CreateEntityMembershipRequestValidator : AbstractValidator<CreateEntityMembershipRequest>
{
    public CreateEntityMembershipRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleForEach(request => request.Roles).NotEmpty().MaximumLength(64).When(request => request.Roles is not null);
    }
}

public sealed class UpdateEntityMembershipRolesRequestValidator : AbstractValidator<UpdateEntityMembershipRolesRequest>
{
    public UpdateEntityMembershipRolesRequestValidator()
    {
        RuleForEach(request => request.Roles).NotEmpty().MaximumLength(64).When(request => request.Roles is not null);
    }
}
