using System.Reflection;
using DIContainer;
using FluentValidation;

namespace Auction.Helpers;

public static class ValidatorRegistrator
{
    public static ServiceCollection RegisterValidators(this ServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t =>
                     t is { IsClass: true, IsAbstract: false, BaseType.IsGenericType: true } &&
                     t.BaseType.GetGenericTypeDefinition() == typeof(AbstractValidator<>)))
        {
            var baseType = type.BaseType!;
            services.AddTransient(baseType, type);
        }

        return services;
    }
}