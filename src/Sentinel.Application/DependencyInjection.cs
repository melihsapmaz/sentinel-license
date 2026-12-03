using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Application.Common.Behaviors;
using Sentinel.Application.Common.Messaging;

namespace Sentinel.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Assembly assembly = typeof(ApplicationAssemblyMarker).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        RegisterRequestHandlers(services, assembly);

        // Order matters: Logging wraps Validation, which wraps the inner RequestHandler.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingPipelineBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>));
        services.AddScoped<IRequestDispatcher, RequestDispatcher>();

        return services;
    }

    private static void RegisterRequestHandlers(IServiceCollection services, Assembly assembly)
    {
        Type handlerOpenGeneric = typeof(IRequestHandler<,>);

        foreach (Type implementationType in assembly.GetTypes())
        {
            if (implementationType.IsAbstract || implementationType.IsInterface)
            {
                continue;
            }

            foreach (Type serviceType in implementationType.GetInterfaces())
            {
                if (serviceType.IsGenericType &&
                    serviceType.GetGenericTypeDefinition() == handlerOpenGeneric)
                {
                    services.AddScoped(serviceType, implementationType);
                }
            }
        }
    }
}
