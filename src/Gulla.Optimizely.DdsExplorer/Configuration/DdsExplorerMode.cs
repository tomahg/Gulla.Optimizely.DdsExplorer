namespace Gulla.Optimizely.DdsExplorer.Configuration
{
    /// <summary>
    /// What the explorer may change. Enforced by the API, not only by the page: a request for an
    /// operation the mode does not allow is answered with 403 and changes nothing.
    /// </summary>
    public enum DdsExplorerMode
    {
        /// <summary>Items can be edited and deleted, stores emptied and deleted.</summary>
        Full = 0,

        /// <summary>Items can be edited, but nothing can be deleted: no item, no store, and no store emptied.</summary>
        DisableDelete = 1,

        /// <summary>Stores and items can be browsed and viewed only.</summary>
        ReadOnly = 2
    }

    /// <summary>The kinds of change the explorer makes, as far as <see cref="DdsExplorerMode"/> is concerned.</summary>
    public enum DdsExplorerOperation
    {
        /// <summary>Saving an edited item.</summary>
        Edit,

        /// <summary>Deleting one or more items, emptying a store or deleting a store.</summary>
        Delete
    }

    public static class DdsExplorerModeExtensions
    {
        /// <summary>
        /// Whether <paramref name="mode"/> allows <paramref name="operation"/>. A mode that is not
        /// one of the defined values allows nothing.
        /// </summary>
        public static bool Allows(this DdsExplorerMode mode, DdsExplorerOperation operation) => operation switch
        {
            DdsExplorerOperation.Edit => mode is DdsExplorerMode.Full or DdsExplorerMode.DisableDelete,
            DdsExplorerOperation.Delete => mode == DdsExplorerMode.Full,
            _ => false
        };

        public static bool CanEdit(this DdsExplorerMode mode) => mode.Allows(DdsExplorerOperation.Edit);

        public static bool CanDelete(this DdsExplorerMode mode) => mode.Allows(DdsExplorerOperation.Delete);
    }
}
