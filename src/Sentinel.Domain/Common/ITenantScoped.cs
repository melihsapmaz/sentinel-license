namespace Sentinel.Domain.Common;

public interface ITenantScoped
{
    Guid TenantId { get; }
}
