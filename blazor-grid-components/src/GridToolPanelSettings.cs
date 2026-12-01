using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;

namespace Syncfusion.Blazor.Grids
{
    /// <summary>
    /// Configures the sidebar tool panel of the Grid. The settings apply only when <see cref="SfGrid{TValue}.EnableToolPanel"/> is <c>true</c>.
    /// </summary>
    public partial class GridToolPanelSettings : SfDataBoundComponent
    {
        /// <summary>
        /// Defines the parent component.
        /// </summary>
        /// <exclude />
        protected override SfBaseComponent? MainParent { get; set; }

        [CascadingParameter]
        internal IGrid? Parent { get; set; }

        [CascadingParameter]
        internal IGrid? BaseParent { get; set; }

        /// <summary>
        /// Gets or sets the edge of the Grid where the side bar is docked. The edge is mirrored in RTL mode.
        /// </summary>
        /// <value>The default value is <see cref="ToolPanelPosition.Right"/>.</value>
        /// <remarks>Runtime changes can be made with <see cref="SfGrid{TValue}.SetSideBarPositionAsync(ToolPanelPosition)"/>.</remarks>
        [Parameter]
        [DefaultValue(ToolPanelPosition.Right)]
        public ToolPanelPosition Position { get; set; } = ToolPanelPosition.Right;

        private ToolPanelPosition _position { get; set; } = ToolPanelPosition.Right;

        /// <summary>
        /// Gets or sets whether the opened panel pushes the Grid content or overlays it.
        /// </summary>
        /// <value>The default value is <see cref="ToolPanelDisplayType.Push"/>.</value>
        /// <remarks>This setting controls the layout while a panel is open.</remarks>
        [Parameter]
        [DefaultValue(ToolPanelDisplayType.Push)]
        public ToolPanelDisplayType Type { get; set; } = ToolPanelDisplayType.Push;

        private ToolPanelDisplayType _type { get; set; } = ToolPanelDisplayType.Push;

        /// <summary>
        /// Gets or sets the width of the opened panel in pixels, for example <c>280px</c> or <c>280</c>.
        /// </summary>
        /// <value>The default value is <c>280px</c>.</value>
        /// <remarks>Only pixel values are supported. Other units fall back to the default width while a panel is open.</remarks>
        [Parameter]
        [DefaultValue("280px")]
        public string Width { get; set; } = "280px";

        private string _width { get; set; } = "280px";

        /// <summary>
        /// Gets or sets a value indicating whether the whole side bar is hidden until <see cref="SfGrid{TValue}.ToggleSideBarAsync(bool?)"/> is called.
        /// </summary>
        /// <value><c>true</c> to hide the side bar initially; otherwise, <c>false</c>. The default value is <c>false</c>.</value>
        /// <remarks>The sidebar can be shown at runtime with <see cref="SfGrid{TValue}.ToggleSideBarAsync(bool?)"/>.</remarks>
        [Parameter]
        [DefaultValue(false)]
        public bool HiddenByDefault { get; set; }

        private bool _hiddenByDefault { get; set; }

        /// <summary>
        /// Gets or sets whether the first configured panel is opened on the initial render when <see cref="DefaultToolPanel"/> is not set.
        /// </summary>
        /// <value><c>true</c> to open the first panel; otherwise, <c>false</c>. The default value is <c>false</c>.</value>
        /// <remarks><see cref="DefaultToolPanel"/> takes precedence when it identifies a configured panel.</remarks>
        [Parameter]
        [DefaultValue(false)]
        public bool OpenByDefault { get; set; }

        private bool _openByDefault { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the side bar button strip is hidden. The opened panel stays available through <see cref="SfGrid{TValue}.OpenToolPanelAsync(string)"/>.
        /// </summary>
        /// <value><c>true</c> to hide the button strip; otherwise, <c>false</c>. The default value is <c>false</c>.</value>
        /// <remarks>This hides panel buttons without closing the active panel.</remarks>
        [Parameter]
        [DefaultValue(false)]
        public bool HideButtons { get; set; }

        private bool _hideButtons { get; set; }

        /// <summary>
        /// Gets or sets the id of the panel that is opened on the initial render.
        /// </summary>
        /// <value>The default value is <c>null</c>; when <see cref="OpenByDefault"/> is <c>false</c>, all panels start closed.</value>
        /// <remarks>The id must match a configured <see cref="GridToolPanel.Id"/>.</remarks>
        [Parameter]
        [DefaultValue(null)]
        public string? DefaultToolPanel { get; set; }

        private string? _defaultToolPanel { get; set; }

        /// <summary>
        /// Gets or sets the panels shown in the side bar. The order defines the button order. Use this parameter as an alternative to nested <see cref="GridToolPanels"/> markup.
        /// </summary>
        /// <value>The default value is <c>null</c>. When no panels are configured, the built-in Columns panel is used.</value>
        /// <remarks>When this list contains items, it takes precedence over nested <see cref="GridToolPanels"/> content.</remarks>
        /// <example>
        /// <code><![CDATA[
        /// <SfGrid DataSource="@Orders" EnableToolPanel="true">
        ///     <GridToolPanelSettings DefaultToolPanel="columns">
        ///         <GridToolPanels>
        ///             <GridToolPanel Id="columns" Type="ToolPanelType.Columns" />
        ///             <GridToolPanel Id="info" HeaderText="Info">
        ///                 <GridToolPanelTemplate><div>Custom content</div></GridToolPanelTemplate>
        ///             </GridToolPanel>
        ///         </GridToolPanels>
        ///     </GridToolPanelSettings>
        /// </SfGrid>
        /// ]]></code>
        /// </example>
        [Parameter]
        [DefaultValue(null)]
        public List<GridToolPanel>? ToolPanels { get; set; }

        private List<GridToolPanel>? _toolPanels { get; set; }

        /// <summary>
        /// Gets or sets nested markup that defines the tool panels.
        /// </summary>
        /// <value>The nested <see cref="GridToolPanel"/> components.</value>
        /// <remarks>Use this parameter as an alternative to <see cref="ToolPanels"/>.</remarks>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        private readonly List<GridToolPanel> _nestedToolPanels = new List<GridToolPanel>();

        internal IEnumerable<GridToolPanel> GetToolPanels()
        {
            return ToolPanels != null && ToolPanels.Count > 0 ? ToolPanels : _nestedToolPanels;
        }

        internal async Task RegisterToolPanelAsync(GridToolPanel panel)
        {
            _nestedToolPanels.Add(panel);
            if (Parent != null)
            {
                await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
            }
        }

        internal static async Task<GridToolPanelSettings> Initialize(SfDataBoundComponent baseComponent)
        {
            var settings = new GridToolPanelSettings();
            settings.Parent = (IGrid)baseComponent;
            settings.BaseParent = (IGrid)baseComponent;
            await settings.OnInitializedAsync().ConfigureAwait(true);
            return settings;
        }

        /// <summary>
        /// Initializes and sets default values.
        /// </summary>
        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync().ConfigureAwait(true);
            MainParent = (SfBaseComponent)BaseParent!;
            Parent?.UpdateChildProperties("ToolPanelSettings", this);
            _position = Position;
            _type = Type;
            _width = Width;
            _hiddenByDefault = HiddenByDefault;
            _openByDefault = OpenByDefault;
            _hideButtons = HideButtons;
            _defaultToolPanel = DefaultToolPanel;
            _toolPanels = ToolPanels;
        }

        /// <summary>
        /// Updates property values when component parameters are set.
        /// </summary>
        protected override async Task OnParametersSetAsync()
        {
            await base.OnParametersSetAsync().ConfigureAwait(true);
            Position = _position = await UpdateProperty(nameof(Position), Position, _position).ConfigureAwait(true);
            Type = _type = await UpdateProperty(nameof(Type), Type, _type).ConfigureAwait(true);
            Width = _width = await UpdateProperty(nameof(Width), Width, _width).ConfigureAwait(true);
            HiddenByDefault = _hiddenByDefault = await UpdateProperty(nameof(HiddenByDefault), HiddenByDefault, _hiddenByDefault).ConfigureAwait(true);
            OpenByDefault = _openByDefault = await UpdateProperty(nameof(OpenByDefault), OpenByDefault, _openByDefault).ConfigureAwait(true);
            HideButtons = _hideButtons = await UpdateProperty(nameof(HideButtons), HideButtons, _hideButtons).ConfigureAwait(true);
            DefaultToolPanel = _defaultToolPanel = await UpdateProperty(nameof(DefaultToolPanel), DefaultToolPanel, _defaultToolPanel).ConfigureAwait(true);
            ToolPanels = _toolPanels = await UpdateProperty(nameof(ToolPanels), ToolPanels, _toolPanels).ConfigureAwait(true);
        }
    }
}
