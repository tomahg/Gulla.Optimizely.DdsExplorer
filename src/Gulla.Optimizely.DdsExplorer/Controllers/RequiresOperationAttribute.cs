using System;
using Gulla.Optimizely.DdsExplorer.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Gulla.Optimizely.DdsExplorer.Controllers
{
    /// <summary>
    /// Refuses the action with 403 unless the configured <see cref="DdsExplorerOptions.Mode"/>
    /// allows <see cref="Operation"/>. A resource filter, so it runs before model binding and the
    /// action: a refused request touches nothing. Reads <see cref="IOptions{TOptions}"/>, the value
    /// from startup, the same one the page is rendered with.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RequiresOperationAttribute : Attribute, IResourceFilter
    {
        public RequiresOperationAttribute(DdsExplorerOperation operation)
        {
            Operation = operation;
        }

        public DdsExplorerOperation Operation { get; }

        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var mode = context.HttpContext.RequestServices.GetRequiredService<IOptions<DdsExplorerOptions>>().Value.Mode;
            if (mode.Allows(Operation))
            {
                return;
            }

            context.Result = new ObjectResult(new { message = RefusalMessage(mode, Operation) })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }

        internal static string RefusalMessage(DdsExplorerMode mode, DdsExplorerOperation operation) => mode switch
        {
            DdsExplorerMode.ReadOnly => "DDS Explorer is configured as read-only. Nothing can be edited or deleted.",
            DdsExplorerMode.DisableDelete => "DDS Explorer is configured with deleting disabled. Items can be edited, but nothing can be deleted.",
            _ => $"DDS Explorer's mode ({mode}) does not allow {operation.ToString().ToLowerInvariant()}."
        };
    }
}
