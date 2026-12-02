using System.Reflection;
using Sentinel.Application;
using Sentinel.Domain;
using Sentinel.Infrastructure;
using Shouldly;
using Xunit;

namespace Sentinel.UnitTests.Architecture;

public sealed class CleanArchitectureDependencyTests
{
    [Fact]
    public void Domain_Should_Have_Zero_Project_Or_External_Package_Dependencies()
    {
        Assembly domainAssembly = typeof(DomainAssemblyMarker).Assembly;

        string[] referencedNames = domainAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        referencedNames.ShouldNotContain(name =>
            name.StartsWith("Sentinel.", StringComparison.Ordinal));

        referencedNames.ShouldAllBe(name =>
            name.StartsWith("System", StringComparison.Ordinal) ||
            string.Equals(name, "netstandard", StringComparison.Ordinal) ||
            string.Equals(name, "mscorlib", StringComparison.Ordinal) ||
            string.Equals(name, "Microsoft.CSharp", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_Should_Not_Depend_On_Infrastructure_Or_Api()
    {
        Assembly applicationAssembly = typeof(ApplicationAssemblyMarker).Assembly;

        string[] referencedNames = applicationAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        referencedNames.ShouldNotContain("Sentinel.Infrastructure");
        referencedNames.ShouldNotContain("Sentinel.Api");
    }

    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Api()
    {
        Assembly infrastructureAssembly = typeof(InfrastructureAssemblyMarker).Assembly;

        string[] referencedNames = infrastructureAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        referencedNames.ShouldNotContain("Sentinel.Api");
    }
}
