using System;
using EPiServer.Shell.Modules;
using Gulla.Optimizely.DdsExplorer.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Gulla.Optimizely.DdsExplorer.Configuration
{
    /// <summary>
    /// The explorer lives below the protected module root, like the rest of the CMS UI, so rules a
    /// site sets for that path (blocked on front-end servers, CSP, redirects) cover it too. The root
    /// is configurable (<see cref="ProtectedModuleOptions.RootPath"/>, <c>~/Optimizely/</c> by default),
    /// so the path is resolved at startup rather than written into the route attributes.
    /// <see cref="DdsExplorerOptions.RoutePrefix"/> overrides it.
    /// </summary>
    internal static class DdsExplorerRoute
    {
        /// <summary>The module name, as in <c>modules/_protected/Gulla.Optimizely.DdsExplorer</c>.</summary>
        public const string ModuleName = "Gulla.Optimizely.DdsExplorer";

        /// <summary>
        /// The base path without leading or trailing slash, e.g. <c>Optimizely/Gulla.Optimizely.DdsExplorer</c>:
        /// the configured <see cref="DdsExplorerOptions.RoutePrefix"/> if there is one, otherwise the
        /// module path below the protected module root.
        /// </summary>
        public static string BasePath(ProtectedModuleOptions protectedModuleOptions, DdsExplorerOptions explorerOptions)
        {
            var prefix = Normalize(explorerOptions?.RoutePrefix);
            if (prefix.Length > 0)
            {
                return prefix;
            }

            var root = Normalize(protectedModuleOptions?.RootPath ?? "~/Optimizely/");
            return root.Length == 0 ? ModuleName : root + "/" + ModuleName;
        }

        private static string Normalize(string path) => (path ?? "").Trim().TrimStart('~').Trim('/');

        /// <summary>
        /// Replaces the <see cref="DdsExplorerController.RoutePrefix"/> placeholder that starts the
        /// explorer's controller routes with the resolved base path.
        /// </summary>
        public static string Rewrite(string template, string basePath)
        {
            if (template == null || !template.StartsWith(DdsExplorerController.RoutePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return template;
            }

            var rest = template.Substring(DdsExplorerController.RoutePrefix.Length);
            return rest.Length == 0 || rest[0] == '/' ? basePath + rest : template;
        }
    }

    internal sealed class DdsExplorerRouteConvention : IControllerModelConvention
    {
        private readonly string _basePath;

        public DdsExplorerRouteConvention(string basePath)
        {
            _basePath = basePath;
        }

        public void Apply(ControllerModel controller)
        {
            if (controller.ControllerType.Assembly != typeof(DdsExplorerRouteConvention).Assembly)
            {
                return;
            }

            foreach (var selector in controller.Selectors)
            {
                if (selector.AttributeRouteModel != null)
                {
                    selector.AttributeRouteModel.Template = DdsExplorerRoute.Rewrite(selector.AttributeRouteModel.Template, _basePath);
                }
            }
        }
    }

    internal sealed class DdsExplorerMvcSetup : IConfigureOptions<MvcOptions>
    {
        private readonly IOptions<ProtectedModuleOptions> _protectedModuleOptions;
        private readonly IOptions<DdsExplorerOptions> _explorerOptions;

        public DdsExplorerMvcSetup(IOptions<ProtectedModuleOptions> protectedModuleOptions, IOptions<DdsExplorerOptions> explorerOptions)
        {
            _protectedModuleOptions = protectedModuleOptions;
            _explorerOptions = explorerOptions;
        }

        public void Configure(MvcOptions options)
        {
            options.Conventions.Add(new DdsExplorerRouteConvention(DdsExplorerRoute.BasePath(_protectedModuleOptions.Value, _explorerOptions.Value)));
        }
    }
}
