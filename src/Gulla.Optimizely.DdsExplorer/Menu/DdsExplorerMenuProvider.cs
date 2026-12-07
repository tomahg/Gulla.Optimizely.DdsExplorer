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

        public DdsExplorerMenuProvider(IOptions<ProtectedModuleOptions> protectedModuleOptions)
        {
            _protectedModuleOptions = protectedModuleOptions;
        }

        public IEnumerable<MenuItem> GetMenuItems()
        {
            return
            [
                new SubPathUrlMenuItem("DDS Explorer", MenuPaths.Global + "/cms/admin/tools/ddsexplorer", "/" + DdsExplorerRoute.BasePath(_protectedModuleOptions.Value))
                {
                    AuthorizationPolicy = DdsExplorerAuthorizationPolicy.Default,
                    SortIndex = 1337
                }
            ];
        }
    }
}
