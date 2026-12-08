using System.Collections.Generic;

namespace Gulla.Optimizely.DdsExplorer.Configuration
{
    public class DdsExplorerOptions
    {
        /// <summary>
        /// Number of items per page in a store's item list.
        /// </summary>
        public int PageSize { get; set; } = 50;

        /// <summary>
        /// What the explorer may change: <see cref="DdsExplorerMode.Full"/> (the default),
        /// <see cref="DdsExplorerMode.DisableDelete"/> (edit, but never delete) or
        /// <see cref="DdsExplorerMode.ReadOnly"/> (view only). Enforced by the API as well as the page.
        /// Read once at startup; changing it needs a restart.
        /// </summary>
        public DdsExplorerMode Mode { get; set; } = DdsExplorerMode.Full;

        /// <summary>
        /// The explorer's path, relative to the site root, e.g. <c>admin-tools/dds</c>. When empty,
        /// the explorer lives below the protected module root: <c>Optimizely/Gulla.Optimizely.DdsExplorer</c>
        /// by default. Read once at startup; changing it needs a restart.
        /// </summary>
        public string RoutePrefix { get; set; }

        /// <summary>
        /// Store name prefixes that mark a store as belonging to Optimizely itself. Such stores get
        /// a "System" badge and an extra warning before they are emptied or deleted — deleting one
        /// can break the site. They are never blocked; this is a warning, not a lock.
        /// Matched case-insensitively.
        /// </summary>
        public List<string> SystemStorePrefixes { get; set; } =
        [
            "EPiServer.",
            "Episerver.",
            "Optimizely.",
            "Mediachase.",
            "EPiServer_",
            "Episerver_",
            "Optimizely_",
            "Forms.",
            "Find."
        ];
    }
}
