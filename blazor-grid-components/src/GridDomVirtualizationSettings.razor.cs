using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;

namespace Syncfusion.Blazor.Grids
{
    /// <summary>
    /// Configures DOM virtualization for the grid. Declare it as a child of <see cref="SfGrid{TValue}"/>
    /// together with <see cref="SfGrid{TValue}.EnableDomVirtualization"/>.
    /// </summary>
    public partial class GridDomVirtualizationSettings<TValue> : SfDataBoundComponent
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
        /// Defines the child content.
        /// </summary>
        /// <exclude/>
        [Parameter]
        [JsonIgnore]
        public RenderFragment? ChildContent { get; set; }

        /// <summary>
        /// Gets or sets the number of additional rows rendered before and after the visible viewport.
        /// </summary>
        /// <value>
        /// An <see cref="int"/> that specifies the number of buffered rows rendered outside the visible viewport.
        /// The default value is <see langword="null"/>.
        /// </value>
        /// <remarks>
        /// <para>
        /// This property controls the number of additional row elements maintained in the Document Object Model (DOM)
        /// before and after the visible viewport.
        /// </para>
        /// <para>
        /// Increasing the value can provide smoother scrolling by keeping more row elements readily available,
        /// at the cost of additional memory usage.
        /// </para>
        /// <para>
        /// This property is applicable only when
        /// <see cref="SfGrid{TValue}.EnableDomVirtualization"/> is <see langword="true"/>.
        /// </para>
        /// </remarks>
        [Parameter]
        public int? RowBuffer { get; set; }

        private int? _rowBuffer { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of row elements maintained in the Document Object Model (DOM).
        /// </summary>
        /// <value>
        /// An <see cref="int"/> that specifies the maximum number of row elements retained in the DOM.
        /// The default value is <c>500</c>.
        /// </value>
        /// <remarks>
        /// <para>
        /// This property controls the maximum number of row elements maintained and reused by DOM virtualization.
        /// </para>
        /// <para>
        /// Configure this value to accommodate the visible rows together with any additional rows
        /// rendered through <see cref="RowBuffer"/>.
        /// </para>
        /// <para>
        /// Larger values can improve scrolling continuity, while smaller values can reduce memory usage.
        /// </para>
        /// <para>
        /// This property is applicable only when
        /// <see cref="SfGrid{TValue}.EnableDomVirtualization"/> is <see langword="true"/>.
        /// </para>
        /// </remarks>
        [Parameter]
        public int? MaxPoolSize { get; set; } = 500;

        private int? _maxPoolSize { get; set; }

        /// <summary>
        /// Gets the effective row buffer used by the DOM virtualization renderer.
        /// </summary>
        internal int GetEffectiveRowBuffer() => RowBuffer ?? 0;

        /// <summary>
        /// Gets the effective maximum number of row elements maintained in the DOM.
        /// </summary>
        internal int GetEffectiveMaxPoolSize() => MaxPoolSize ?? 500;

        /// <summary>
        /// Initializes the component and registers it with the parent grid.
        /// </summary>
        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync().ConfigureAwait(true);
            MainParent = (SfBaseComponent)BaseParent!;
            Parent?.UpdateChildProperties("DomVirtualizationSettings", this);
            _rowBuffer = RowBuffer;
            _maxPoolSize = MaxPoolSize;
        }

        /// <summary>
        /// Applies the updated parameters and propagates changes to the parent grid.
        /// </summary>
        protected override async Task OnParametersSetAsync()
        {
            await base.OnParametersSetAsync().ConfigureAwait(true);

            RowBuffer = _rowBuffer = await UpdateProperty(nameof(RowBuffer), RowBuffer, _rowBuffer).ConfigureAwait(true);
            MaxPoolSize = _maxPoolSize = await UpdateProperty(nameof(MaxPoolSize), MaxPoolSize, _maxPoolSize).ConfigureAwait(true);

            Parent?.UpdateChildProperties("DomVirtualizationSettings", this);

            if (PropertyChanges.Count > 0 && BaseParent != null)
            {
                ((SfBaseComponent)BaseParent).PropertyChanges.TryAdd("DomVirtualizationSettings", this);
                PropertyChanges.Clear();
                await BaseParent.PropertyChanged().ConfigureAwait(true);
            }
        }

        internal async Task UpdateProperties(string key, object value)
        {
            if (key == nameof(RowBuffer))
            {
                var rowBuffer = DirectParameters.TryGetValue("RowBuffer", out object? val) ? (int?)val : RowBuffer;
                RowBuffer = _rowBuffer = await UpdateProperty(nameof(RowBuffer), rowBuffer, (int?)value).ConfigureAwait(true);
            }
            else if (key == nameof(MaxPoolSize))
            {
                var maxPoolSize = DirectParameters.TryGetValue("MaxPoolSize", out object? val) ? (int?)val : MaxPoolSize;
                MaxPoolSize = _maxPoolSize = await UpdateProperty(nameof(MaxPoolSize), maxPoolSize, (int?)value).ConfigureAwait(true);
            }
        }
    }
}
