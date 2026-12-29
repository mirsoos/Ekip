using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.CompleteOnboardingTour;

public sealed record CompleteOnboardingTourCommand(Guid UserId) : ICommand;