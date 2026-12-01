using Microsoft.AspNetCore.Components;

namespace Syncfusion.Blazor.Grids
{
    /// <summary>
    /// Defines the collection of declarative tool panels for a Grid.
    /// </summary>
    public partial class GridToolPanels
    {
        /// <summary>
        /// Gets or sets the nested tool panel components.
        /// </summary>
        /// <value>The declarative <see cref="GridToolPanel"/> components.</value>
        /// <remarks>Use this collection inside <see cref="GridToolPanelSettings"/>.</remarks>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }
    }
}
