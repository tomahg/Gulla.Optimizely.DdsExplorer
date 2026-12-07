using System.Collections.Generic;
using EPiServer.Shell.Modules;
using EPiServer.Shell.Navigation;
using EPiServer.Shell.Navigation.Internal;
using Gulla.Optimizely.DdsExplorer.Configuration;
using Microsoft.Extensions.Options;

namespace Gulla.Optimizely.DdsExplorer.Menu
{
    [MenuProvider]
    public class DdsExplorerMenuProvider : IMenuProvider, IEPiProductMenuProvider
    {
        private readonly IOptions<ProtectedModuleOptions> _protectedModuleOptions;
        private readonly IOptions<DdsExplorerOptions> _explorerOptions;

        public DdsExplorerMenuProvider(IOptions<ProtectedModuleOptions> protectedModuleOptions, IOptions<DdsExplorerOptions> explorerOptions)
        {
            _protectedModuleOptions = protectedModuleOptions;
            _explorerOptions = explorerOptions;
        }

        public IEnumerable<MenuItem> GetMenuItems()
        {
            return
            [
                new SubPathUrlMenuItem("DDS Explorer", MenuPaths.Global + "/cms/admin/tools/ddsexplorer", "/" + DdsExplorerRoute.BasePath(_protectedModuleOptions.Value, _explorerOptions.Value))
                {
                    AuthorizationPolicy = DdsExplorerAuthorizationPolicy.Default,
                    SortIndex = 1337
                }
            ];
        }
    }
}
