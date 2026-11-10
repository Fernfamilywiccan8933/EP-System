using FluentValidation;

namespace EProcurement.Application.Platform;

public sealed class CreateGovernmentEntityRequestValidator : AbstractValidator<CreateGovernmentEntityRequest>
{
    public CreateGovernmentEntityRequestValidator()
    {
        RuleFor(request => request.Code).NotEmpty().MaximumLength(64);
        RuleFor(request => request.NameEn).NotEmpty().MaximumLength(256);
        RuleFor(request => request.NameAr).NotEmpty().MaximumLength(256);
    }
}

public sealed class UpdateGovernmentEntityRequestValidator : AbstractValidator<UpdateGovernmentEntityRequest>
{
    public UpdateGovernmentEntityRequestValidator()
    {
        RuleFor(request => request.NameEn).MaximumLength(256).When(request => request.NameEn is not null);
        RuleFor(request => request.NameAr).MaximumLength(256).When(request => request.NameAr is not null);
        RuleFor(request => request.Status)
            .Must(status => status is null || status is "Active" or "Suspended")
            .WithMessage("Status must be Active or Suspended.");
    }
}

public sealed class CreateCrossEntityGrantRequestValidator : AbstractValidator<CreateCrossEntityGrantRequest>
{
    public CreateCrossEntityGrantRequestValidator()
    {
        RuleFor(request => request.SourceGovernmentEntityId).NotEmpty();
        RuleFor(request => request.TargetGovernmentEntityId).NotEmpty();
        RuleFor(request => request)
            .Must(request => request.SourceGovernmentEntityId != request.TargetGovernmentEntityId)
            .WithMessage("Source and target entities must differ.");
        RuleFor(request => request.Scope).Equal("OperationalReport");
    }
}
