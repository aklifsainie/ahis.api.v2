using ahis.template.api.Controllers.v1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ahis.template.test.TestFeatures;

public class EndpointMatrixTest
{
    [Fact]
    public void Matrix_matches_controller_routes_and_authorization_metadata()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers().AddApplicationPart(typeof(CountryController).Assembly);
        using var provider = services.BuildServiceProvider();
        var actions = provider.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>();
        var actual = actions.SelectMany(action =>
        {
            var verbs = action.ActionConstraints!.OfType<HttpMethodActionConstraint>().Single().HttpMethods;
            return verbs.Select(verb => $"{verb} /{action.AttributeRouteInfo!.Template} {Access(action)}");
        });

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "AhisApiTemplate.sln")))
            root = root.Parent;
        Assert.NotNull(root);
        var documented = File.ReadLines(Path.Combine(root.FullName, "docs", "architecture", "endpoint-matrix.md"))
            .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
            .Select(line => string.Join(" ", line.Split('|').Skip(1).Take(3)
                .Select(cell => cell.Trim().Trim('`'))));

        Assert.Equal(actual.Order().ToArray(), documented.Order().ToArray());
    }

    private static string Access(ControllerActionDescriptor action)
    {
        if (action.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return "AllowAnonymous";
        var requirements = action.EndpointMetadata.OfType<IAuthorizeData>().Select(data =>
        {
            var name = data.Policy ?? "Authorize";
            if (data.Roles != null) name += $" Roles={data.Roles}";
            if (data.AuthenticationSchemes != null) name += $" ({data.AuthenticationSchemes})";
            return name;
        });
        return string.Join(" + ", requirements.DefaultIfEmpty("None"));
    }
}
