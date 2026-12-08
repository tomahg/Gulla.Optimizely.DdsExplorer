using EPiServer.Shell.Modules;
using Gulla.Optimizely.DdsExplorer.Configuration;
using Gulla.Optimizely.DdsExplorer.Services;
using Gulla.Optimizely.DdsExplorer.ViewModels;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Gulla.Optimizely.DdsExplorer.Controllers
{
    [Route(RoutePrefix)]
    [Authorize(Policy = DdsExplorerAuthorizationPolicy.Default)]
    public class DdsExplorerController : Controller
    {
        /// <summary>
        /// Placeholder that starts the explorer's route templates. <see cref="DdsExplorerRouteConvention"/>
        /// replaces it at startup with the path below the protected module root.
        /// </summary>
        public const string RoutePrefix = "DdsExplorer";

        private readonly IAntiforgery _antiforgery;
        private readonly AntiforgeryOptions _antiforgeryOptions;
        private readonly SystemStoreClassifier _classifier;
        private readonly string _basePath;
        private readonly DdsExplorerMode _mode;

        public DdsExplorerController(IAntiforgery antiforgery, IOptions<AntiforgeryOptions> antiforgeryOptions, SystemStoreClassifier classifier, IOptions<ProtectedModuleOptions> protectedModuleOptions, IOptions<DdsExplorerOptions> explorerOptions)
        {
            _basePath = DdsExplorerRoute.BasePath(protectedModuleOptions.Value, explorerOptions.Value);
            _mode = explorerOptions.Value.Mode;
            _antiforgery = antiforgery;
            _antiforgeryOptions = antiforgeryOptions.Value;
            _classifier = classifier;
        }

        [HttpGet("")]
        public IActionResult Index() => Page("Index", null);

        /// <summary>
        /// A sub-path of the menu item's URL, so <see cref="Menu.SubPathUrlMenuItem"/> still counts
        /// as selected here and the Settings rail loads. Catch-all so a store name may hold a slash.
        /// </summary>
        [HttpGet("store/{*name}")]
        public IActionResult Store(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return RedirectToAction(nameof(Index));
            }

            return Page("Store", name);
        }

        private IActionResult Page(string view, string storeName)
        {
            // The request token is what dds-explorer.js sends with its API calls. The CMS shell's
            // own chrome takes its token from the hidden field @Html.AntiForgeryToken() renders
            // in _Layout, which reuses the tokens generated here.
            var tokens = _antiforgery.GetAndStoreTokens(HttpContext);

            return View(view, new DdsExplorerViewModel
            {
                Root = Url.Content("~/" + _basePath),
                StoreName = storeName,
                IsSystemStore = storeName != null && _classifier.IsSystem(storeName),
                Mode = _mode,
                AntiforgeryHeaderName = tokens.HeaderName ?? _antiforgeryOptions.HeaderName ?? "RequestVerificationToken",
                AntiforgeryToken = tokens.RequestToken
            });
        }
    }
}
