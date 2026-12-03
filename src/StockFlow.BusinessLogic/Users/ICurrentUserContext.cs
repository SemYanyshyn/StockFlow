using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Users;

public interface ICurrentUserContext
{
    User CurrentUser { get; }

    bool IsAuthenticated => true;

    int UserId => CurrentUser.Id;

    UserRole Role => CurrentUser.Role;

    bool IsAdmin => Role == UserRole.Admin;
}
