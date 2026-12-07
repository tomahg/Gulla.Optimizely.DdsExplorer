using EPiServer.Shell.Modules;
using Gulla.Optimizely.DdsExplorer.Configuration;
using System.Reflection;
using Gulla.Optimizely.DdsExplorer.Controllers;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Gulla.Optimizely.DdsExplorer.Tests
{
    public class RouteTests
    {
        [Theory]
        [InlineData("~/Optimizely/", "Optimizely/Gulla.Optimizely.DdsExplorer")]
        [InlineData("~/EPiServer/", "EPiServer/Gulla.Optimizely.DdsExplorer")]
        [InlineData("~/admin/", "admin/Gulla.Optimizely.DdsExplorer")]
        [InlineData("/cms/ui", "cms/ui/Gulla.Optimizely.DdsExplorer")]
        [InlineData("~/", "Gulla.Optimizely.DdsExplorer")]
        public void The_base_path_follows_the_protected_module_root(string rootPath, string expected)
        {
            Assert.Equal(expected, DdsExplorerRoute.BasePath(new ProtectedModuleOptions { RootPath = rootPath }, new DdsExplorerOptions()));
        }

        [Fact]
        public void The_default_root_is_Optimizely()
        {
            Assert.Equal("Optimizely/Gulla.Optimizely.DdsExplorer", DdsExplorerRoute.BasePath(new ProtectedModuleOptions(), new DdsExplorerOptions()));
        }

        [Theory]
        [InlineData("admin-tools/dds", "admin-tools/dds")]
        [InlineData("/Optimizely/ddsexplorer/", "Optimizely/ddsexplorer")]
        [InlineData("~/DdsExplorer", "DdsExplorer")]
        public void A_configured_route_prefix_replaces_the_whole_path(string routePrefix, string expected)
        {
            var options = new DdsExplorerOptions { RoutePrefix = routePrefix };
            Assert.Equal(expected, DdsExplorerRoute.BasePath(new ProtectedModuleOptions { RootPath = "~/admin/" }, options));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("/")]
        public void An_empty_route_prefix_falls_back_to_the_module_path(string routePrefix)
        {
            var options = new DdsExplorerOptions { RoutePrefix = routePrefix };
            Assert.Equal("admin/Gulla.Optimizely.DdsExplorer", DdsExplorerRoute.BasePath(new ProtectedModuleOptions { RootPath = "~/admin/" }, options));
        }

        [Theory]
        [InlineData("DdsExplorer", "Optimizely/Gulla.Optimizely.DdsExplorer")]
        [InlineData("DdsExplorer/api", "Optimizely/Gulla.Optimizely.DdsExplorer/api")]
        [InlineData("DdsExplorerOther", "DdsExplorerOther")]
        [InlineData("store/{*name}", "store/{*name}")]
        public void Only_the_placeholder_prefix_is_replaced(string template, string expected)
        {
            Assert.Equal(expected, DdsExplorerRoute.Rewrite(template, "Optimizely/Gulla.Optimizely.DdsExplorer"));
        }

        [Theory]
        [InlineData(typeof(DdsExplorerController), "admin/Gulla.Optimizely.DdsExplorer")]
        [InlineData(typeof(DdsExplorerApiController), "admin/Gulla.Optimizely.DdsExplorer/api")]
        public void The_convention_moves_both_controllers_below_the_root(Type controllerType, string expected)
        {
            var controller = new ControllerModel(controllerType.GetTypeInfo(), []);
            controller.Selectors.Add(new SelectorModel
            {
                AttributeRouteModel = new AttributeRouteModel(controllerType.GetCustomAttribute<Microsoft.AspNetCore.Mvc.RouteAttribute>())
            });

            new DdsExplorerRouteConvention("admin/Gulla.Optimizely.DdsExplorer").Apply(controller);

            Assert.Equal(expected, controller.Selectors[0].AttributeRouteModel.Template);
        }
    }
}
