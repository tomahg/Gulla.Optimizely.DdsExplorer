using System.Reflection;
using Gulla.Optimizely.DdsExplorer.Configuration;
using Gulla.Optimizely.DdsExplorer.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Gulla.Optimizely.DdsExplorer.Tests
{
    /// <summary>
    /// The mode is enforced by the API, not just by the page: hiding a button does not stop a
    /// direct request.
    /// </summary>
    public class ModeTests
    {
        [Theory]
        [InlineData(DdsExplorerMode.Full, DdsExplorerOperation.Edit, true)]
        [InlineData(DdsExplorerMode.Full, DdsExplorerOperation.Delete, true)]
        [InlineData(DdsExplorerMode.DisableDelete, DdsExplorerOperation.Edit, true)]
        [InlineData(DdsExplorerMode.DisableDelete, DdsExplorerOperation.Delete, false)]
        [InlineData(DdsExplorerMode.ReadOnly, DdsExplorerOperation.Edit, false)]
        [InlineData(DdsExplorerMode.ReadOnly, DdsExplorerOperation.Delete, false)]
        public void Each_mode_allows_exactly_its_operations(DdsExplorerMode mode, DdsExplorerOperation operation, bool allowed)
        {
            Assert.Equal(allowed, mode.Allows(operation));
        }

        [Fact]
        public void An_undefined_mode_allows_nothing()
        {
            var mode = (DdsExplorerMode)42;

            Assert.False(mode.Allows(DdsExplorerOperation.Edit));
            Assert.False(mode.Allows(DdsExplorerOperation.Delete));
        }

        [Fact]
        public void The_default_mode_is_full()
        {
            Assert.Equal(DdsExplorerMode.Full, new DdsExplorerOptions().Mode);
        }

        [Theory]
        [InlineData("ReadOnly", DdsExplorerMode.ReadOnly)]
        [InlineData("DisableDelete", DdsExplorerMode.DisableDelete)]
        [InlineData("Full", DdsExplorerMode.Full)]
        public void The_mode_binds_from_configuration(string value, DdsExplorerMode expected)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { ["Gulla:DdsExplorer:Mode"] = value })
                .Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddLogging();
            services.AddDdsExplorer();

            Assert.Equal(expected, services.BuildServiceProvider().GetRequiredService<IOptions<DdsExplorerOptions>>().Value.Mode);
        }

        public static TheoryData<string, DdsExplorerOperation> MutatingActions => new()
        {
            { nameof(DdsExplorerApiController.SaveItem), DdsExplorerOperation.Edit },
            { nameof(DdsExplorerApiController.DeleteItem), DdsExplorerOperation.Delete },
            { nameof(DdsExplorerApiController.DeleteItems), DdsExplorerOperation.Delete },
            { nameof(DdsExplorerApiController.EmptyStore), DdsExplorerOperation.Delete },
            { nameof(DdsExplorerApiController.DeleteStore), DdsExplorerOperation.Delete }
        };

        [Theory]
        [MemberData(nameof(MutatingActions))]
        public void Every_mutating_action_requires_its_operation(string action, DdsExplorerOperation operation)
        {
            var method = typeof(DdsExplorerApiController).GetMethod(action);

            Assert.Equal(operation, method.GetCustomAttribute<RequiresOperationAttribute>()?.Operation);
        }

        /// <summary>
        /// Guards against a new endpoint that changes data but was never marked: anything that is
        /// not a GET must carry <see cref="RequiresOperationAttribute"/>.
        /// </summary>
        [Fact]
        public void No_action_other_than_a_get_goes_unchecked()
        {
            var unchecked_ = typeof(DdsExplorerApiController)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any(a => a.HttpMethods.Any(h => h != "GET")))
                .Where(m => m.GetCustomAttribute<RequiresOperationAttribute>() == null)
                .Select(m => m.Name);

            Assert.Empty(unchecked_);
        }

        [Theory]
        [InlineData(DdsExplorerMode.ReadOnly, DdsExplorerOperation.Edit)]
        [InlineData(DdsExplorerMode.ReadOnly, DdsExplorerOperation.Delete)]
        [InlineData(DdsExplorerMode.DisableDelete, DdsExplorerOperation.Delete)]
        public void A_refused_operation_is_answered_with_403_before_the_action_runs(DdsExplorerMode mode, DdsExplorerOperation operation)
        {
            var context = Context(mode);

            new RequiresOperationAttribute(operation).OnResourceExecuting(context);

            var result = Assert.IsType<ObjectResult>(context.Result);
            Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        }

        [Theory]
        [InlineData(DdsExplorerMode.Full, DdsExplorerOperation.Edit)]
        [InlineData(DdsExplorerMode.Full, DdsExplorerOperation.Delete)]
        [InlineData(DdsExplorerMode.DisableDelete, DdsExplorerOperation.Edit)]
        public void An_allowed_operation_is_let_through(DdsExplorerMode mode, DdsExplorerOperation operation)
        {
            var context = Context(mode);

            new RequiresOperationAttribute(operation).OnResourceExecuting(context);

            Assert.Null(context.Result);
        }

        private static ResourceExecutingContext Context(DdsExplorerMode mode)
        {
            var services = new ServiceCollection();
            services.Configure<DdsExplorerOptions>(o => o.Mode = mode);

            var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
            return new ResourceExecutingContext(actionContext, new List<IFilterMetadata>(), new List<IValueProviderFactory>());
        }
    }
}
