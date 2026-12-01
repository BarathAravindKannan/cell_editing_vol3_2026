using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using System.Threading.Tasks;

namespace Syncfusion.Blazor.Grids
{
    /// <summary>
    /// Specifies the edge of the Grid where the tool panel side bar is docked.
    /// </summary>
    public enum ToolPanelPosition
    {
        /// <summary>
        /// Docks the side bar to the right edge of the Grid. The edge is mirrored in RTL mode.
        /// </summary>
        Right,

        /// <summary>
        /// Docks the side bar to the left edge of the Grid. The edge is mirrored in RTL mode.
        /// </summary>
        Left
    }

    /// <summary>
    /// Specifies how an opened tool panel is laid out relative to the Grid content.
    /// </summary>
    public enum ToolPanelDisplayType
    {
        /// <summary>
        /// The opened panel pushes (narrows) the Grid content.
        /// </summary>
        Push,

        /// <summary>
        /// The opened panel overlays the Grid content.
        /// </summary>
        Over
    }

    /// <summary>
    /// Specifies the kind of content shown by a tool panel.
    /// </summary>
    public enum ToolPanelType
    {
        /// <summary>
        /// Built-in panel that lists the Grid columns with checkboxes to show or hide them.
        /// </summary>
        Columns,

        /// <summary>
        /// Built-in panel that filters Grid columns.
        /// </summary>
        Filters,

        /// <summary>
        /// Built-in panel that edits the selected Grid row.
        /// </summary>
        Edit,

        /// <summary>
        /// Panel whose content is supplied through <see cref="GridToolPanel.GridToolPanelTemplate"/>.
        /// </summary>
        Custom
    }

    /// <summary>
    /// Defines a single tool panel shown in the Grid side bar.
    /// </summary>
    public partial class GridToolPanel : ComponentBase
    {
        [CascadingParameter]
        internal GridToolPanelSettings? ParentSettings { get; set; }

        /// <summary>
        /// Gets or sets the unique id of the panel. Built-in Columns panel uses <c>columns</c> when no id is given.
        /// </summary>
        /// <value>The panel id. The default value is <c>null</c>.</value>
        /// <remarks>Use this id with <see cref="SfGrid{TValue}.OpenToolPanelAsync(string)"/> and <see cref="GridToolPanelSettings.DefaultToolPanel"/>.</remarks>
        [Parameter]
        public string? Id { get; set; }

        /// <summary>
        /// Gets or sets the kind of the panel.
        /// </summary>
        /// <value>The default value is <see cref="ToolPanelType.Custom"/>.</value>
        /// <remarks>Built-in types use Grid functionality; <see cref="ToolPanelType.Custom"/> renders <see cref="GridToolPanelTemplate"/>.</remarks>
        [Parameter]
        public ToolPanelType Type { get; set; } = ToolPanelType.Custom;

        /// <summary>
        /// Gets or sets the text shown on the side bar button.
        /// </summary>
        /// <value>The button text. Built-in panels fall back to a localized default.</value>
        /// <remarks>Used as the panel button's accessible name.</remarks>
        [Parameter]
        public string? HeaderText { get; set; }

        /// <summary>
        /// Gets or sets the CSS class of the icon shown on the side bar button.
        /// </summary>
        /// <value>The icon CSS class. The default value is <c>null</c>.</value>
        /// <remarks>Built-in panels use their default icon when this value is omitted.</remarks>
        [Parameter]
        public string? IconCss { get; set; }

        /// <summary>
        /// Gets or sets the tooltip of the side bar button.
        /// </summary>
        /// <value>The tooltip text. The default value is <c>null</c>.</value>
        /// <remarks>The tooltip is shown for the panel button.</remarks>
        [Parameter]
        public string? Tooltip { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the panel button is shown.
        /// </summary>
        /// <value><c>true</c> to show the panel; otherwise, <c>false</c>. The default value is <c>true</c>.</value>
        /// <remarks>Hidden panels cannot be opened from the button strip.</remarks>
        [Parameter]
        public bool Visible { get; set; } = true;

        /// <summary>
        /// Gets or sets the field names included in the built-in Filters or Edit panel.
        /// </summary>
        /// <value>Null includes all otherwise eligible fields; an empty list includes none.</value>
        /// <remarks>This setting is used only by the built-in Filters and Edit panels.</remarks>
        [Parameter]
        public List<string>? Columns { get; set; }

        /// <summary>
        /// Gets or sets the content rendered for a <see cref="ToolPanelType.Custom"/> panel.
        /// </summary>
        /// <value>The panel content. The default value is <c>null</c>.</value>
        /// <remarks>This content is ignored for built-in panel types.</remarks>
        [Parameter]
        public RenderFragment? GridToolPanelTemplate { get; set; }

        /// <exclude />
        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync().ConfigureAwait(true);
            if (ParentSettings != null)
            {
                await ParentSettings.RegisterToolPanelAsync(this).ConfigureAwait(true);
            }
        }
    }

}
