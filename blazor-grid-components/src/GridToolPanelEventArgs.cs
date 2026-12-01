using Microsoft.AspNetCore.Components;

namespace Syncfusion.Blazor.Grids
{
    /// <summary>
    /// Provides data for the <see cref="GridEvents{TValue}.ToolPanelOpen"/> and <see cref="GridEvents{TValue}.ToolPanelClose"/> events.
    /// </summary>
    public class ToolPanelEventArgs : GridEventBaseArgs
    {
        /// <summary>
        /// Gets the id of the panel being opened or closed.
        /// </summary>
        /// <value>The panel id.</value>
        /// <remarks>For a panel switch, this is the destination id.</remarks>
        public string? PanelId { get; internal set; }

        /// <summary>
        /// Gets or sets a value indicating whether the operation is canceled.
        /// </summary>
        /// <value><c>true</c> to cancel the open or close; otherwise, <c>false</c>. The default value is <c>false</c>.</value>
        /// <remarks>This property is honored by the before-open and before-close events.</remarks>
        public bool Cancel { get; set; }

        /// <summary>
        /// Gets the type of the panel being opened or closed.
        /// </summary>
        /// <value>The configured panel type.</value>
        /// <remarks>Set by the Grid before invoking the callback.</remarks>
        public ToolPanelType Type { get; internal set; }

        /// <summary>
        /// Gets the id of the previously opened panel when switching panels.
        /// </summary>
        /// <value>The previous panel id, or <c>null</c> when no panel was open.</value>
        /// <remarks>This value is <c>null</c> when opening the first panel.</remarks>
        public string? PreviousPanelId { get; internal set; }
    }

    /// <summary>
    /// Provides data for the <see cref="GridEvents{TValue}.ToolPanelOpened"/> and <see cref="GridEvents{TValue}.ToolPanelClosed"/> events.
    /// </summary>
    public class ToolPanelStateEventArgs : GridEventBaseArgs
    {
        /// <summary>
        /// Gets the id of the panel that was opened or closed.
        /// </summary>
        /// <value>The panel id.</value>
        /// <remarks>Set by the Grid before invoking the callback.</remarks>
        public string? PanelId { get; internal set; }

        /// <summary>
        /// Gets the type of the panel that was opened or closed.
        /// </summary>
        /// <value>The configured panel type.</value>
        /// <remarks>Set by the Grid before invoking the callback.</remarks>
        public ToolPanelType Type { get; internal set; }

        /// <summary>
        /// Gets the id of the previously opened panel when switching panels.
        /// </summary>
        /// <value>The previous panel id, or <c>null</c> when no panel was open.</value>
        /// <remarks>This value is <c>null</c> when opening the first panel.</remarks>
        public string? PreviousPanelId { get; internal set; }
    }

    /// <summary>
    /// Provides data for the <see cref="GridEvents{TValue}.ToolPanelCreated"/> event.
    /// </summary>
    public class ToolPanelCreatedEventArgs : GridEventBaseArgs
    {
        /// <summary>
        /// Gets the id of the panel that was rendered.
        /// </summary>
        /// <value>The id of the rendered panel.</value>
        /// <remarks>Set by the Grid when the panel content is first rendered.</remarks>
        public string? PanelId { get; internal set; }

        /// <summary>
        /// Gets the type of the panel that was rendered.
        /// </summary>
        /// <value>The configured panel type.</value>
        /// <remarks>Set by the Grid when the panel content is first rendered.</remarks>
        public ToolPanelType Type { get; internal set; }

        /// <summary>
        /// Gets the panel element reference.
        /// </summary>
        /// <value>A reference to the rendered panel element.</value>
        /// <remarks>The reference is available after the panel content is rendered.</remarks>
        public ElementReference Element { get; internal set; }
    }
}
