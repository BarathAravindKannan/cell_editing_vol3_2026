using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Syncfusion.Blazor.Data;
using Microsoft.AspNetCore.Components.Web;
using Syncfusion.Blazor.Internal;

namespace Syncfusion.Blazor.Grids.Internal
{
    /// <summary>
    /// Renders the sidebar tool panel (button strip and the opened panel) inside the Grid.
    /// </summary>
    /// <exclude />
    public partial class ToolPanelHost<TValue> : ComponentBase, IDisposable
    {
        internal sealed class ToolPanelDescriptor
        {
            public string Id { get; init; } = string.Empty;

            public ToolPanelType Type { get; init; }

            public string HeaderText { get; init; } = string.Empty;

            public string IconCss { get; init; } = string.Empty;

            public string Tooltip { get; init; } = string.Empty;

            public RenderFragment? GridToolPanelTemplate { get; init; }

            public List<string>? Columns { get; init; }
        }

        private const double StripWidth = 47;
        private const string DefaultWidth = "280px";

        private List<ToolPanelDescriptor> _panels = new List<ToolPanelDescriptor>();
        private bool _initialPanelApplied;
        private bool _initialVisibilityApplied;
        private readonly HashSet<string> _createdPanels = new HashSet<string>(StringComparer.Ordinal);
        private string _searchText = string.Empty;
        private string _filterSearchText = string.Empty;
        private string? _draggedColumnField;
        private ToolPanelPosition? _positionOverride;
        private ElementReference _panelElement;
        private Syncfusion.Blazor.Inputs.SfTextBox? _searchInputComponent;
        private ElementReference _tabListElement;
        private bool _focusPanelOnRender;
        private bool _focusTabListOnRender;
        private TValue? _editDraft;
        private TValue? _editingRecord;
        private TValue? _editOriginal;
        private List<TValue> _editingRecords = new List<TValue>();
        private List<int> _editRowIndices = new List<int>();
        private readonly Queue<(GridColumn Column, object? Value)> _pendingEditFieldValues = new Queue<(GridColumn, object?)>();
        private EditContext? _editContext;
        private ValidationMessageStore? _editValidationMessages;
        private GridEditorValueContext? _toolPanelEditorContext;
        private object? _editSourceData;
        private int _editRowIndex = -1;
        private object _editFormKey = new object();
        private bool _isEditing;
        private bool _isSavingEdit;
        private bool _isProcessingEditFieldValue;
        private bool _isColumnDragging;
        private bool _disposed;

        [CascadingParameter]
        internal SfGrid<TValue>? Parent { get; set; }

        private ISyncfusionStringLocalizer? Localizer => Parent?.Localizer;

        private string L(string key, string fallback)
        {
            string? text = Localizer?.GetText(GridLocaleKeys.Prefix + key);
            return string.IsNullOrEmpty(text) || text.StartsWith(GridLocaleKeys.Prefix, StringComparison.Ordinal) ? fallback : text;
        }

        internal bool IsSavingEdit => _isSavingEdit;

        internal ToolPanelDescriptor? OpenedPanel { get; private set; }

        internal bool IsSideBarVisible { get; private set; } = true;

        private bool IsSelectedColumnForDrop =>
            !_isColumnDragging && !string.IsNullOrEmpty(_draggedColumnField);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            Parent?.EventAggregator.Add("RowStateChanged", OnRowStateChanged);
            Parent?.EventAggregator.Add("FilterComponentUpdate", OnHeaderFilterUpdate);
        }

        /// <inheritdoc/>
        protected override void OnParametersSet()
        {
            if (Parent == null || !Parent.EnableToolPanel)
            {
                return;
            }
            _panels = ResolvePanels();
            if (OpenedPanel != null && !_panels.Contains(OpenedPanel))
            {
                OpenedPanel = _panels.FirstOrDefault(panel => panel.Id == OpenedPanel.Id);
            }
            if (!_initialVisibilityApplied && Parent.ToolPanelConfiguration != null)
            {
                IsSideBarVisible = Parent.ToolPanelConfiguration.HiddenByDefault != true;
                _initialVisibilityApplied = true;
            }
            if (!_initialPanelApplied)
            {
                string? initialId = Parent.ToolPanelConfiguration?.DefaultToolPanel;
                if (string.IsNullOrEmpty(initialId))
                {
                    if (Parent.ToolPanelConfiguration?.OpenByDefault == true)
                    {
                        OpenedPanel = _panels.FirstOrDefault();
                        _initialPanelApplied = OpenedPanel != null;
                    }
                    else
                    {
                        _initialPanelApplied = true;
                    }
                }
                else
                {
                    var initialPanel = _panels.FirstOrDefault(panel => panel.Id == initialId);
                    if (initialPanel != null)
                    {
                        OpenedPanel = initialPanel;
                        _initialPanelApplied = true;
                    }
                }
            }
            SyncEditFormWithSelection();
        }

        private readonly Dictionary<string, int> _filterItemVersions = new Dictionary<string, int>();

        private int GetFilterItemVersion(GridColumn column) =>
            _filterItemVersions.TryGetValue(column.Uid, out int version) ? version : 0;

        private void OnHeaderFilterUpdate(object args)
        {
            var filterModule = Parent?.FilterModule;
            var column = filterModule?.FilterIconColumn;
            if (OpenedPanel?.Type != ToolPanelType.Filters || filterModule == null || column == null ||
                !filterModule.FilterIconIsClicked || string.IsNullOrEmpty(column.Uid))
            {
                return;
            }
            _filterItemVersions[column.Uid] = GetFilterItemVersion(column) + 1;
            _ = InvokeAsync(StateHasChanged);
        }

        private void OnRowStateChanged(object args)
        {
            _ = InvokeAsync(async () =>
            {
                await Task.Yield();
                SyncEditFormWithSelection();
                StateHasChanged();
            });
        }

        private void SyncEditFormWithSelection()
        {
            if (Parent == null || OpenedPanel?.Type != ToolPanelType.Edit)
            {
                return;
            }

            if (_isSavingEdit)
            {
                return;
            }

            var allSelectedRecords = Parent.SelectedRecords;
            var selectedRows = GetSelectedRows();
            if (allSelectedRecords.Count == 0)
            {
                ResetEditForm();
                return;
            }

            if (selectedRows.Count != allSelectedRecords.Count ||
                (selectedRows.Count > 1 && !HasPrimaryKeyColumn()))
            {
                ResetEditForm();
                return;
            }

            var selectedRecords = selectedRows.Select(GetSelectedRecord).ToList();
            var selectedRowIndices = selectedRows.Where(row => row.Index.HasValue)
                .Select(row => (int)row.Index!).ToList();
            bool sourceChanged = _editSourceData != null && !ReferenceEquals(_editSourceData, Parent.DataSource);
            if (!sourceChanged && IsSameEditedSelection(selectedRecords, selectedRowIndices))
            {
                return;
            }

            _editingRecords = selectedRecords
                .Select(record => (TValue)CloneUtils.CloneStaticObjectType(record!, typeof(TValue), false))
                .ToList();
            _editingRecord = selectedRecords[0];
            _editOriginal = (TValue)CloneUtils.CloneStaticObjectType(_editingRecord!, typeof(TValue), false);
            _editDraft = default;
            _editRowIndices = selectedRowIndices;
            _editRowIndex = selectedRowIndices.FirstOrDefault(-1);
            _editContext = null;
            _editValidationMessages = null;
            _toolPanelEditorContext = null;
            _isEditing = false;
            _editSourceData = Parent.DataSource;
            if (Parent.EditSettings?.AllowEditing == true && IsEditModeSupported())
            {
                BeginSelectedRowEdit();
            }
        }

        private List<Row<object>> GetSelectedRows()
        {
            return Parent?.SelectionModule?.GetRowsObject()?
                .Where(row => row.IsSelected && row.IsDataRow &&
                    !row.RowType.Equals("DetailRow", StringComparison.Ordinal))
                .ToList() ?? new List<Row<object>>();
        }

        private bool HasPrimaryKeyColumn()
        {
            return GridUtils.GetColumns(Parent!)
                .Where(column => column.IsPrimaryKey && !string.IsNullOrEmpty(column.Field))
                .Any();
        }

        private bool IsSameEditedSelection(List<TValue> selectedRecords, List<int> selectedRowIndices)
        {
            if (_editingRecords.Count != selectedRecords.Count)
            {
                return false;
            }

            var primaryKeyColumns = GridUtils.GetColumns(Parent!)
                .Where(column => column.IsPrimaryKey && !string.IsNullOrEmpty(column.Field))
                .ToList();
            if (primaryKeyColumns.Count == 0)
            {
                return _editRowIndices.SequenceEqual(selectedRowIndices) &&
                    _editingRecords.Zip(selectedRecords).All(pair => AreRecordValuesEqual(pair.First, pair.Second));
            }

            foreach (var selectedRecord in selectedRecords)
            {
                var matchingRecord = _editingRecords.FirstOrDefault(record => primaryKeyColumns.All(column =>
                    Equals(Parent!.PropHelper?.GetObject(column.Field!, record),
                        Parent.PropHelper?.GetObject(column.Field!, selectedRecord))));
                if (matchingRecord == null || !AreRecordValuesEqual(matchingRecord, selectedRecord))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Disposes the host's managed event subscriptions.
        /// </summary>
        /// <param name="disposing">Whether managed resources should be released.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing || _disposed)
            {
                return;
            }

            Parent?.EventAggregator.Remove("RowStateChanged", OnRowStateChanged);
            Parent?.EventAggregator.Remove("FilterComponentUpdate", OnHeaderFilterUpdate);
            _disposed = true;
        }

        private List<ToolPanelDescriptor> ResolvePanels()
        {
            var result = new List<ToolPanelDescriptor>();
            var configured = Parent!.ToolPanelConfiguration?.GetToolPanels().ToList();
            if (configured == null || configured.Count == 0)
            {
                return new List<ToolPanelDescriptor>
                {
                    new ToolPanelDescriptor
                    {
                        Id = "columns",
                        Type = ToolPanelType.Columns,
                        HeaderText = L("ToolPanelColumns", "Columns"),
                        IconCss = "e-columns",
                        Tooltip = L("ToolPanelColumns", "Columns")
                    }
                };
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in configured)
            {
                if (item == null || !item.Visible)
                {
                    continue;
                }
                string? panelId = item.Id;
                string? headerText = item.HeaderText;
                if (item.Type == ToolPanelType.Columns)
                {
                    panelId ??= "columns";
                    headerText ??= L("ToolPanelColumns", "Columns");
                }
                else if (item.Type == ToolPanelType.Filters)
                {
                    panelId ??= "filters";
                    headerText ??= L("ToolPanelFilters", "Filters");
                }
                else if (item.Type == ToolPanelType.Edit)
                {
                    panelId ??= "edit";
                    headerText ??= L("ToolPanelEdit", "Edit");
                }
                if (string.IsNullOrEmpty(panelId) || !ids.Add(panelId))
                {
                    continue;
                }
                headerText ??= panelId;
                string defaultIconCss = item.Type switch
                {
                    ToolPanelType.Columns => "e-columns",
                    ToolPanelType.Filters => "e-filter",
                    ToolPanelType.Edit => "e-edit",
                    _ => "e-info"
                };
                string iconCss = string.IsNullOrWhiteSpace(item.IconCss) ? defaultIconCss : item.IconCss;
                result.Add(new ToolPanelDescriptor
                {
                    Id = panelId,
                    Type = item.Type,
                    HeaderText = headerText,
                    IconCss = iconCss,
                    Tooltip = item.Tooltip ?? headerText,
                    GridToolPanelTemplate = item.GridToolPanelTemplate,
                    Columns = item.Columns
                });
            }
            return result;
        }

        internal bool IsDockedLeftPublic() => Parent != null && IsDockedLeft();

        /// <inheritdoc/>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender && Parent != null)
            {
                await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
            }

            var panel = OpenedPanel;
            var gridEvents = Parent?.GridEvents;
            if (panel != null && _createdPanels.Add(panel.Id) &&
                gridEvents?.ToolPanelCreated.HasDelegate == true)
            {
                await gridEvents.ToolPanelCreated.InvokeAsync(new ToolPanelCreatedEventArgs
                {
                    PanelId = panel.Id,
                    Type = panel.Type,
                    Element = _panelElement,
                    Parent = Parent
                }).ConfigureAwait(true);
            }

            if (_focusPanelOnRender && panel != null)
            {
                _focusPanelOnRender = false;
                if (panel.Type == ToolPanelType.Columns ||
                    panel.Type == ToolPanelType.Filters && Parent?.AllowFiltering == true && GetFilterableColumns().Any())
                {
                    if (_searchInputComponent != null)
                    {
                        await _searchInputComponent.FocusAsync().ConfigureAwait(true);
                    }
                }
                else
                {
                    await _panelElement.FocusAsync().ConfigureAwait(true);
                }
            }

            if (_focusTabListOnRender && IsSideBarVisible)
            {
                _focusTabListOnRender = false;
                await _tabListElement.FocusAsync().ConfigureAwait(true);
            }
        }

        private bool IsDockedLeft()
        {
            bool rtl = Parent!.EnableRtl;
            ToolPanelPosition position = _positionOverride ?? Parent.ToolPanelConfiguration?.Position ?? ToolPanelPosition.Right;
            return (position == ToolPanelPosition.Left) != rtl;
        }

        private double GetPanelWidth()
        {
            string width = Parent!.ToolPanelConfiguration?.Width ?? DefaultWidth;
            string number = width.Trim();
            if (number.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            {
                number = number.Substring(0, number.Length - 2);
            }
            if (double.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) && parsed > 0)
            {
                return parsed;
            }
            return 280;
        }

        internal bool IsOverType() => Parent?.ToolPanelConfiguration?.Type == ToolPanelDisplayType.Over;

        internal bool IsToolPanelShowing() => OpenedPanel != null;

        internal bool ShouldPreserveGridTableWidth() => !IsOverType() && (IsSideBarVisible || OpenedPanel != null);

        internal async Task RefreshAsync(string? panelId)
        {
            if (OpenedPanel == null || panelId != null && !string.Equals(panelId, OpenedPanel.Id, StringComparison.Ordinal))
            {
                return;
            }

            SyncEditFormWithSelection();
            await Parent!.CallStateHasChangedAsync().ConfigureAwait(true);
        }

        internal async Task SetSideBarPositionAsync(ToolPanelPosition position)
        {
            if (!Enum.IsDefined(position))
            {
                throw new ArgumentOutOfRangeException(nameof(position), position, "The sidebar position must be Left or Right.");
            }

            if (_positionOverride == position)
            {
                return;
            }

            _positionOverride = position;
            await Parent!.CallStateHasChangedAsync().ConfigureAwait(true);
        }

        internal string GetRootClass()
        {
            string classes = "e-toolpanel " + (IsDockedLeft() ? "e-toolpanel-left" : "e-toolpanel-right");
            if (IsOverType())
            {
                classes += " e-toolpanel-over";
            }
            if (OpenedPanel != null)
            {
                classes += " e-toolpanel-opened";
            }
            if (!IsSideBarVisible)
            {
                classes += " e-toolpanel-hidden";
            }
            return classes;
        }

        private string GetRootStyle()
        {
            double panel = OpenedPanel != null ? GetPanelWidth() : 0;
            return FormattableString.Invariant($"--e-toolpanel-panel:{panel}px;");
        }

        internal string GetGridDockStyle()
        {
            double strip = IsSideBarVisible && Parent!.ToolPanelConfiguration?.HideButtons != true ? StripWidth : 0;
            double panel = OpenedPanel != null ? GetPanelWidth() : 0;
            double size = IsOverType() ? strip : strip + panel;
            string minimumHeight = Parent!.EnableToolPanel && Parent.TotalItemCount == 0 ? "min-height:300px;" : string.Empty;
            return FormattableString.Invariant($"--e-toolpanel-size:{size}px;{minimumHeight}");
        }

        private string GetWrapDomId() => $"{Parent!.ID}_toolpanel_wrap";

        private string GetSidebarDomId() => $"{Parent!.ID}_toolpanel_sidebar";

        private string GetSidebarWidth() => FormattableString.Invariant($"{GetPanelWidth()}px");

        private string GetTabDomId(ToolPanelDescriptor panel) => $"{Parent!.ID}_toolpanel_tab_{panel.Id}";

        private string GetPanelDomId(ToolPanelDescriptor panel) => $"{Parent!.ID}_toolpanel_panel_{panel.Id}";

        private IEnumerable<GridColumn> GetListedColumns()
        {
            var columns = GridUtils.GetColumns(Parent!).Where(column => column.ShowInColumnChooser && column.Type != ColumnType.CheckBox);
            if (!string.IsNullOrEmpty(_searchText))
            {
                columns = columns.Where(column => GetToolPanelColumnLabel(column).StartsWith(_searchText, StringComparison.OrdinalIgnoreCase));
            }
            return columns;
        }

        private bool IsColumnDraggable() => Parent!.AllowRowDragAndDrop || Parent.AllowReordering || Parent.AllowGrouping;

        private string GetColumnDraggable(GridColumn column) =>
            IsColumnDraggable() && !string.IsNullOrEmpty(column.Field) ? "true" : "false";

        private static string GetToolPanelColumnLabel(GridColumn column)
        {
            if (!string.IsNullOrWhiteSpace(column.HeaderText))
            {
                return column.HeaderText;
            }
            if (!string.IsNullOrWhiteSpace(column.Field))
            {
                return column.Field;
            }
            return column.Uid;
        }

        private string GetToolPanelColumnCheckboxId(GridColumn column) =>
            $"{Parent!.ID}_{column.Uid}_toolpanel_checkbox";

        private bool ShowGroupArea() => Parent!.AllowGrouping;

        private bool ShowValuesArea() => Parent!.AllowGrouping || Parent.AllowRowDragAndDrop || GetAggregateColumns().Any();

        private int GetVisibleListedColumnCount()
        {
            return GridUtils.GetColumns(Parent!).Count(column =>
                column.ShowInColumnChooser && column.Type != ColumnType.CheckBox && column.Visible);
        }

        private bool AreAllListedColumnsVisible()
        {
            var columns = GetListedColumns().ToList();
            return columns.Count > 0 && columns.All(column => column.Visible);
        }

        private bool AreSomeListedColumnsVisible()
        {
            var columns = GetListedColumns().ToList();
            return columns.Any(column => column.Visible) && columns.Any(column => !column.Visible);
        }

        private string GetListedColumnsCheckboxState()
        {
            return AreAllListedColumnsVisible() ? "true" : AreSomeListedColumnsVisible() ? "mixed" : "false";
        }

        private Task ToggleListedColumnsVisibilityAsync()
        {
            return SetAllListedColumnsVisibleAsync(!AreAllListedColumnsVisible());
        }

        private async Task SetAllListedColumnsVisibleAsync(bool show)
        {
            int remaining = GetVisibleListedColumnCount();
            var targets = new List<GridColumn>();
            foreach (var column in GetListedColumns().ToList())
            {
                if (column.Visible == show)
                {
                    continue;
                }
                if (!show)
                {
                    if (remaining <= 1)
                    {
                        break;
                    }
                    remaining--;
                }
                targets.Add(column);
            }
            string[] uids = targets.Select(column => column.Uid).ToArray();
            if (show)
            {
                await Parent!.ShowColumnsAsync(uids, "Uid").ConfigureAwait(true);
            }
            else
            {
                await Parent!.HideColumnsAsync(uids, "Uid").ConfigureAwait(true);
            }
        }

        private bool IsColumnToggleDisabled(GridColumn column)
        {
            return column.Visible && GetVisibleListedColumnCount() <= 1;
        }

        private IEnumerable<GridColumn> GetFilterableColumns()
        {
            return GridUtils.GetColumns(Parent!).Where(column =>
                column.AllowFiltering && !string.IsNullOrEmpty(column.Field) && IsColumnIncludedInPanel(column));
        }

        private IEnumerable<GridColumn> GetFilterColumns()
        {
            var columns = GetFilterableColumns();
            string searchText = _filterSearchText.Trim();
            return searchText.Length == 0
                ? columns
                : columns.Where(column =>
                    (column.HeaderText ?? column.Field ?? string.Empty).Contains(searchText, StringComparison.OrdinalIgnoreCase));
        }

        private Syncfusion.Blazor.Grids.FilterType GetToolPanelFilterType(GridColumn column)
        {
            string? type = Parent?.FilterModule?.GetFilterType(column);
            return Enum.TryParse(type, out Syncfusion.Blazor.Grids.FilterType filterType) &&
                (filterType == Syncfusion.Blazor.Grids.FilterType.CheckBox ||
                 filterType == Syncfusion.Blazor.Grids.FilterType.Excel)
                ? filterType
                : Syncfusion.Blazor.Grids.FilterType.Menu;
        }

        private bool IsColumnIncludedInPanel(GridColumn column)
        {
            return OpenedPanel?.Columns == null ||
                column.Field != null && OpenedPanel.Columns.Contains(column.Field, StringComparer.Ordinal);
        }

        private bool HasActiveFilter(GridColumn column)
        {
            string? foreignKeyField = column.ForeignKeyValue;
            return Parent?.FilterSettings?.Columns?.Any(filter =>
                filter.Uid == column.Uid || filter.Field == column.Field ||
                !string.IsNullOrEmpty(foreignKeyField) && filter.Field == foreignKeyField) == true;
        }

        private IEnumerable<string> GetGroupedFields()
        {
            return Parent!.GroupSettings?.Columns?.Where(field => !string.IsNullOrEmpty(field)) ?? Enumerable.Empty<string>();
        }

        private IEnumerable<GridAggregateColumn> GetAggregateColumns()
        {
            return Parent!.Aggregates?.Where(aggregate => aggregate.Columns != null)
                .SelectMany(aggregate => aggregate.Columns!)
                .Where(column => !string.IsNullOrEmpty(column.Field)) ?? Enumerable.Empty<GridAggregateColumn>();
        }

        private string GetSelectedDropColumnLabel()
        {
            if (string.IsNullOrEmpty(_draggedColumnField))
            {
                return string.Empty;
            }
            var column = GridUtils.GetColumns(Parent!).FirstOrDefault(item => item.Field == _draggedColumnField);
            return column == null ? _draggedColumnField : GetToolPanelColumnLabel(column);
        }

        private void SelectColumnForDrop(GridColumn column)
        {
            _isColumnDragging = false;
            _draggedColumnField = _draggedColumnField == column.Field ? null : column.Field;
        }

        private string GetColumnHeader(string field)
        {
            return GridUtils.GetColumns(Parent!).FirstOrDefault(column => column.Field == field)?.HeaderText ?? field;
        }

        private void OnSearchInput(ChangeEventArgs args)
        {
            _searchText = args.Value?.ToString() ?? string.Empty;
        }

        private void OnFilterSearchInput(ChangeEventArgs args)
        {
            _filterSearchText = args.Value?.ToString() ?? string.Empty;
        }

        private void OnColumnDragStart(GridColumn column)
        {
            _draggedColumnField = column.Field;
            _isColumnDragging = true;
        }

        private void OnColumnDragEnd()
        {
            _draggedColumnField = null;
            _isColumnDragging = false;
        }

        private async Task OnColumnDropAsync(GridColumn target)
        {
            string? source = _draggedColumnField;
            _draggedColumnField = null;
            _isColumnDragging = false;
            if (Parent!.AllowReordering && !string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(target.Field) && source != target.Field)
            {
                await Parent.ReorderColumnAsync(source, target.Field).ConfigureAwait(true);
            }
        }

        private async Task DropColumnToGroupAsync()
        {
            string? field = _draggedColumnField;
            _draggedColumnField = null;
            _isColumnDragging = false;
            if (Parent!.AllowGrouping && !string.IsNullOrEmpty(field))
            {
                await Parent.GroupColumnAsync(field).ConfigureAwait(true);
            }
        }

        private async Task AddAggregateFromDropAsync()
        {
            string? field = _draggedColumnField;
            _draggedColumnField = null;
            _isColumnDragging = false;
            if (!ShowValuesArea() || string.IsNullOrEmpty(field) || GetAggregateColumns().Any(column => column.Field == field))
            {
                return;
            }

            var aggregates = Parent!.Aggregates ?? new List<GridAggregate>();
            var aggregate = aggregates.FirstOrDefault();
            if (aggregate == null)
            {
                aggregate = GridAggregate.CreateToolPanelAggregate();
                aggregates.Add(aggregate);
            }
            aggregate.AddToolPanelColumn(GridAggregateColumn.CreateToolPanelColumn(field, IsNumericColumn(field) ? AggregateType.Sum : AggregateType.Count));
            await ApplyAggregateChangesAsync(aggregates).ConfigureAwait(true);
        }

        private bool IsNumericColumn(string field)
        {
            ColumnType type = GridUtils.GetColumns(Parent!).FirstOrDefault(column => column.Field == field)?.Type ?? ColumnType.None;
            return type == ColumnType.Integer || type == ColumnType.Long || type == ColumnType.Double || type == ColumnType.Decimal;
        }

        private async Task RemoveAggregateAsync(GridAggregateColumn column)
        {
            var aggregates = Parent!.Aggregates ?? new List<GridAggregate>();
            foreach (var aggregate in aggregates.ToList())
            {
                aggregate.Columns?.Remove(column);
                if (aggregate.Columns?.Count == 0)
                {
                    aggregates.Remove(aggregate);
                }
            }
            await ApplyAggregateChangesAsync(aggregates).ConfigureAwait(true);
        }

        private async Task ApplyAggregateChangesAsync(List<GridAggregate> aggregates)
        {
            Parent!.UpdateChildProperties(nameof(IGrid.Aggregates), aggregates);
            Parent.HasAggregateChanges = true;
            var aggregateModule = Parent.GetReactiveAggregateModule();
            await aggregateModule.RefreshFooterAggregate().ConfigureAwait(true);
            await aggregateModule.UpdateGroupCaptionFooterAggregates().ConfigureAwait(true);
            await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
        }

        private async Task UngroupColumnAsync(string field)
        {
            if (Parent!.AllowGrouping)
            {
                await Parent.UngroupColumnAsync(field).ConfigureAwait(true);
            }
        }

        private void BeginSelectedRowEdit()
        {
            if (_editingRecord == null || Parent?.EditSettings?.AllowEditing != true || !IsEditModeSupported())
            {
                return;
            }

            _editDraft = (TValue)CloneUtils.CloneStaticObjectType(_editingRecord!, typeof(TValue), false);
            _editContext = new EditContext(_editDraft!);
            _editValidationMessages = new ValidationMessageStore(_editContext);
            _toolPanelEditorContext = new GridEditorValueContext(IsEditFieldEditable, IsEditFieldMixed, SetDraftFieldValue);
            _editFormKey = new object();
            _isEditing = true;
        }

        private void ResetEditForm()
        {
            _editDraft = default;
            _editingRecord = default;
            _editOriginal = default;
            _editingRecords.Clear();
            _editRowIndices.Clear();
            _editRowIndex = -1;
            _editContext = null;
            _editValidationMessages = null;
            _toolPanelEditorContext = null;
            _editSourceData = null;
            _isEditing = false;
        }

        private List<(string? Header, List<GridColumn> Columns)> GetEditSections()
        {
            var editable = GetEditColumns().ToHashSet();
            var sections = new List<(string? Header, List<GridColumn> Columns)>();
            var loose = new List<GridColumn>();
            void Walk(IEnumerable<GridColumn>? columns)
            {
                foreach (var column in columns ?? Enumerable.Empty<GridColumn>())
                {
                    if (column.Columns != null && column.Columns.Count > 0)
                    {
                        if (loose.Count > 0)
                        {
                            sections.Add((null, loose.ToList()));
                            loose.Clear();
                        }
                        var leaves = new List<GridColumn>();
                        CollectLeaves(column, leaves);
                        leaves = leaves.Where(editable.Contains).ToList();
                        if (leaves.Count > 0)
                        {
                            sections.Add((column.HeaderText ?? column.Field, leaves));
                        }
                    }
                    else if (editable.Contains(column))
                    {
                        loose.Add(column);
                    }
                }
            }
            Walk(Parent!.Columns);
            if (loose.Count > 0)
            {
                sections.Add((null, loose));
            }
            return sections.Count > 0 ? sections : new List<(string? Header, List<GridColumn> Columns)> { (null, editable.ToList()) };
        }

        private static void CollectLeaves(GridColumn column, List<GridColumn> leaves)
        {
            foreach (var child in column.Columns ?? new List<GridColumn>())
            {
                if (child.Columns != null && child.Columns.Count > 0)
                {
                    CollectLeaves(child, leaves);
                }
                else
                {
                    leaves.Add(child);
                }
            }
        }

        private IEnumerable<GridColumn> GetEditColumns()
        {
            return GridUtils.GetColumns(Parent!).Where(column =>
                column.Type != ColumnType.CheckBox && column.Visible && !string.IsNullOrEmpty(column.Field) &&
                IsColumnIncludedInPanel(column));
        }

        private string GetEditFieldInputId(GridColumn column)
        {
            string field = column.Field!;
            if (column.IsForeignColumn() &&
                GridUtils.GetColumns(Parent!).Count(item => item.IsForeignColumn() && item.Field == field) > 1)
            {
                return column.Uid;
            }

            return column.IsForeignColumn() || !field.Contains('.', StringComparison.Ordinal)
                ? field
                : Edit<TValue>.GetComplexName(field);
        }

        private static bool IsEditFieldReadOnly(GridColumn column)
        {
            return !column.AllowEditing || column.IsPrimaryKey || column.IsIdentity;
        }

        private bool IsEditModeSupported()
        {
            return Parent?.EditSettings?.Mode is EditMode.Normal or EditMode.Dialog or EditMode.Batch or EditMode.Cell;
        }

        private bool UsesBatchEditPath()
        {
            return Parent?.EditSettings?.Mode == EditMode.Batch;
        }

        private static TValue GetSelectedRecord(Row<object> row)
        {
            return (TValue)(row.EditedData ?? row.Data)!;
        }

        private bool IsEditFieldEditable(GridColumn column)
        {
            return Parent?.EditSettings?.AllowEditing == true && IsEditModeSupported() && !IsEditFieldReadOnly(column);
        }

        private bool IsEditFieldMixed(GridColumn column)
        {
            if (_editingRecords.Count < 2 || string.IsNullOrEmpty(column.Field) || Parent?.PropHelper == null)
            {
                return false;
            }

            object? firstValue = Parent.PropHelper.GetObject(column.Field, _editingRecords[0]);
            return _editingRecords.Skip(1).Any(record =>
                !Equals(firstValue, Parent.PropHelper.GetObject(column.Field, record)));
        }

        private string? GetEditSelectionMessage()
        {
            if (_isSavingEdit && _editingRecords.Count > 0)
            {
                return null;
            }

            int selectedRecordCount = Parent?.SelectedRecords.Count ?? 0;
            if (selectedRecordCount == 0)
            {
                return L("ToolPanelNoRowSelected", "No row is selected, select a row to edit");
            }

            var selectedRows = GetSelectedRows();
            if (selectedRows.Count != selectedRecordCount)
            {
                return L("ToolPanelCurrentViewOnly", "Only rows in the current view can be edited in the ToolPanel.");
            }

            if (selectedRows.Count > 1 && !HasPrimaryKeyColumn())
            {
                return L("ToolPanelPrimaryKeyRequired", "Multi-row editing requires a primary-key column.");
            }

            return null;
        }

        private static EditType GetEditType(GridColumn column)
        {
            return column.Type == ColumnType.Boolean && column.EditType == EditType.DefaultEdit
                ? EditType.BooleanEdit
                : column.EditType;
        }

        private string? GetEditDisplayValue(GridColumn column, TValue? record = default)
        {
            if (IsEditFieldMixed(column))
            {
                return string.Empty;
            }

            record ??= _editingRecord;
            if (record == null || string.IsNullOrEmpty(column.Field))
            {
                return string.Empty;
            }

            object? value = Parent!.PropHelper?.GetObject(column.Field, record);
            object? foreignSource = column.GetForeignData() ?? column.ColumnData;
            if (column.IsForeignColumn() && value != null && foreignSource is IEnumerable<object> foreignData)
            {
                string keyField = column.ForeignKeyField ?? column.Field;
                object? foreignRecord = foreignData.FirstOrDefault(record =>
                    Equals(DataUtil.GetObject(keyField, record), value));
                if (foreignRecord != null && !string.IsNullOrEmpty(column.ForeignKeyValue))
                {
                    value = DataUtil.GetObject(column.ForeignKeyValue, foreignRecord);
                }
            }

            if (value != null && !string.IsNullOrEmpty(column.Format))
            {
                return DataUtil.GetFormattedValue(value, column.Format)?.ToString();
            }

            return Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
        }

        private async Task OnLiveEditInputAsync(GridColumn column, ChangeEventArgs args)
        {
            string text = args.Value?.ToString()?.Trim() ?? string.Empty;
            Type? fieldType = column.IsForeignColumn() ? column.ActualType : column.ValueType;
            if (text.Length == 0 || fieldType == null)
            {
                await SetDraftFieldValue(column, null).ConfigureAwait(true);
                return;
            }
            Type target = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
            object? parsed = null;
            try
            {
                if (target == typeof(DateTime))
                {
                    parsed = DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date) ? date : null;
                }
                else if (target == typeof(DateOnly))
                {
                    parsed = DateOnly.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateOnly) ? dateOnly : null;
                }
                else if (target == typeof(DateTimeOffset))
                {
                    parsed = DateTimeOffset.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var offset) ? offset : null;
                }
                else if (target.IsPrimitive || target == typeof(decimal))
                {
                    parsed = Convert.ChangeType(text, target, CultureInfo.CurrentCulture);
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
            {
                parsed = null;
            }
            if (parsed != null)
            {
                await SetDraftFieldValue(column, parsed).ConfigureAwait(true);
            }
        }

        private async Task SetDraftFieldValue(GridColumn column, object? value)
        {
            _pendingEditFieldValues.Enqueue((column, value));
            if (_isProcessingEditFieldValue)
            {
                return;
            }

            _isProcessingEditFieldValue = true;
            try
            {
                GridColumn? lastColumn = null;
                object? lastValue = null;
                bool hasLastValue = false;
                while (_pendingEditFieldValues.Count > 0)
                {
                    var pendingValue = _pendingEditFieldValues.Dequeue();
                    if (hasLastValue && ReferenceEquals(lastColumn, pendingValue.Column) &&
                        Equals(lastValue, pendingValue.Value))
                    {
                        continue;
                    }

                    await ApplyDraftFieldValueAsync(pendingValue.Column, pendingValue.Value).ConfigureAwait(true);
                    lastColumn = pendingValue.Column;
                    lastValue = pendingValue.Value;
                    hasLastValue = true;
                }
            }
            finally
            {
                _isProcessingEditFieldValue = false;
            }
        }

        private async Task ApplyDraftFieldValueAsync(GridColumn column, object? value)
        {
            if (_editDraft == null || _editingRecord == null || _editContext == null ||
                _editingRecords.Count == 0 || string.IsNullOrEmpty(column.Field) || !IsEditFieldEditable(column))
            {
                return;
            }

            bool wasMixed = IsEditFieldMixed(column);
            object? previousValue = Parent!.PropHelper?.GetObject(column.Field, _editDraft);
            if (Equals(previousValue, value) && !wasMixed)
            {
                return;
            }

            Type? fieldType = column.IsForeignColumn() ? column.ActualType : column.ValueType;
            if (fieldType == null)
            {
                ShowEditValidationMessage(column.Field, false, "The selected column has no value type.");
                return;
            }

            Type? nullableFieldType = Nullable.GetUnderlyingType(fieldType);
            if (value == null && fieldType.IsValueType && nullableFieldType == null)
            {
                ShowEditValidationMessage(column.Field, false, "A value is required.");
                return;
            }

            Type targetType = nullableFieldType ?? fieldType;
            if (value != null && !targetType.IsInstanceOfType(value))
            {
                value = Convert.ChangeType(value, targetType, CultureInfo.CurrentCulture);
            }

            ReflectionExtension.SetValue(_editDraft, column.Field, value!, true, options: new SetOptions()
            {
                CreateInstanceForComplexType = true
            });
            var field = _editContext.Field(column.Field);
            _editValidationMessages?.Clear(field);
            _editContext.NotifyFieldChanged(field);
            if (_editContext.GetValidationMessages(field).Any())
            {
                return;
            }

            var editTargets = _editingRecords
                .Select(record => (TValue)CloneUtils.CloneStaticObjectType(record!, typeof(TValue), false))
                .ToList();
            _isSavingEdit = true;
            try
            {
                if (UsesBatchEditPath())
                {
                    await ApplyGridCellEditsAsync(editTargets, column, value).ConfigureAwait(true);
                    if (Parent.IsEdit)
                    {
                        return;
                    }
                }
                else
                {
                    foreach (var target in editTargets)
                    {
                        int rowIndex = await GetUpdatedRowIndexAsync(target).ConfigureAwait(true);
                        if (rowIndex < 0)
                        {
                            continue;
                        }

                        var currentRowData = Parent.Rows.FirstOrDefault(row => row.IsDataRow && row.Index == rowIndex)?.Data;
                        if (currentRowData is not TValue currentRecord ||
                            Equals(Parent.PropHelper?.GetObject(column.Field, currentRecord), value))
                        {
                            continue;
                        }

                        var updatedRecord = (TValue)CloneUtils.CloneStaticObjectType(currentRecord!, typeof(TValue), false);
                        ReflectionExtension.SetValue(updatedRecord, column.Field, value!, true, options: new SetOptions()
                        {
                            CreateInstanceForComplexType = true
                        });
                        await Parent.EditModule!.UpdateRow(rowIndex, updatedRecord!, true).ConfigureAwait(true);
                    }
                }

                var selectedRowIndices = UsesBatchEditPath()
                    ? _editRowIndices.Where(index => Parent.Rows.Any(row => row.IsDataRow && row.Index == index)).ToList()
                    : new List<int>();
                if (!UsesBatchEditPath())
                {
                    foreach (var target in editTargets)
                    {
                        int rowIndex = await GetUpdatedRowIndexAsync(target).ConfigureAwait(true);
                        if (rowIndex < 0 && editTargets.Count == 1)
                        {
                            var updatedRecord = (TValue)CloneUtils.CloneStaticObjectType(target!, typeof(TValue), false);
                            ReflectionExtension.SetValue(updatedRecord, column.Field, value!, true, options: new SetOptions()
                            {
                                CreateInstanceForComplexType = true
                            });
                            rowIndex = await GetUpdatedRowIndexAsync(updatedRecord).ConfigureAwait(true);
                        }

                        if (rowIndex >= 0)
                        {
                            selectedRowIndices.Add(rowIndex);
                        }
                    }
                }

                if (selectedRowIndices.Count > 0 && !Parent.IsEdit)
                {
                    await Parent.SelectionModule!.SelectRows(selectedRowIndices.ToArray(), false).ConfigureAwait(true);
                }

                var selectedRows = GetSelectedRows();
                var selectedRecords = selectedRows.Select(GetSelectedRecord).ToList();
                if (selectedRecords.Count == 0)
                {
                    ResetEditForm();
                    await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
                    return;
                }

                bool sameSelection = HaveSameEditTargets(editTargets, selectedRecords);
                _editingRecords = selectedRecords
                    .Select(record => (TValue)CloneUtils.CloneStaticObjectType(record!, typeof(TValue), false))
                    .ToList();
                _editRowIndices = selectedRows.Where(row => row.Index.HasValue)
                    .Select(row => (int)row.Index!).ToList();
                _editingRecord = selectedRecords[0];
                _editOriginal = (TValue)CloneUtils.CloneStaticObjectType(_editingRecord!, typeof(TValue), false);
                _editRowIndex = _editRowIndices.FirstOrDefault(-1);
                _editSourceData = Parent.DataSource;
                if (!sameSelection || !AreRecordValuesEqual(_editDraft, _editingRecord) ||
                    selectedRecords.Any(record => !Equals(Parent.PropHelper?.GetObject(column.Field, record), value)))
                {
                    BeginSelectedRowEdit();
                }
            }
            finally
            {
                _isSavingEdit = false;
            }

            await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
        }

        private async Task ApplyGridCellEditsAsync(List<TValue> editTargets, GridColumn column, object? value)
        {
            var editRowIndices = _editRowIndices.ToList();
            foreach (var target in editTargets)
            {
                int rowIndex = await GetUpdatedRowIndexAsync(target).ConfigureAwait(true);
                var row = Parent!.Rows.FirstOrDefault(item => item.IsDataRow && item.Index == rowIndex);
                if (row?.Data == null || string.IsNullOrEmpty(column.Field))
                {
                    continue;
                }

                var currentRecord = (TValue)(row.EditedData ?? row.Data);
                if (Equals(Parent.PropHelper?.GetObject(column.Field, currentRecord), value))
                {
                    continue;
                }

                await Parent.EditModule!.EditCellByIndexAndField(rowIndex, column.Field).ConfigureAwait(true);
                var editModule = Parent.EditModule;
                if (!Parent.IsEdit || editModule?.OriginalCell?.IsEdit != true ||
                    editModule.OriginalRow?.Index != rowIndex ||
                    !string.Equals(editModule.OriginalCell.Column?.Field, column.Field, StringComparison.Ordinal) ||
                    editModule.CloneData == null)
                {
                    continue;
                }

                ReflectionExtension.SetValue(editModule.CloneData, column.Field, value!, true, options: new SetOptions()
                {
                    CreateInstanceForComplexType = true
                });
                editModule.EditContext?.NotifyFieldChanged(editModule.EditContext.Field(column.Field));
                editModule.OriginalCell.Changes = true;
                await editModule.SaveCell().ConfigureAwait(true);
                if (Parent.IsEdit)
                {
                    return;
                }
            }

            if (!Parent!.IsEdit && editRowIndices.Count > 0)
            {
                var selectedIndices = editRowIndices
                    .Where(index => Parent.Rows.Any(row => row.IsDataRow && row.Index == index))
                    .ToArray();
                if (selectedIndices.Length > 0)
                {
                    await Parent.SelectionModule!.SelectRows(selectedIndices, false).ConfigureAwait(true);
                }
            }
        }

        private bool HaveSameEditTargets(List<TValue> editTargets, List<TValue> selectedRecords)
        {
            if (editTargets.Count != selectedRecords.Count)
            {
                return false;
            }

            var primaryKeyColumns = GridUtils.GetColumns(Parent!)
                .Where(column => column.IsPrimaryKey && !string.IsNullOrEmpty(column.Field))
                .ToList();
            if (primaryKeyColumns.Count == 0)
            {
                return editTargets.Zip(selectedRecords).All(pair => AreRecordValuesEqual(pair.First, pair.Second));
            }

            return selectedRecords.All(record => editTargets.Any(target => primaryKeyColumns.All(column =>
                Equals(Parent!.PropHelper?.GetObject(column.Field!, target),
                    Parent.PropHelper?.GetObject(column.Field!, record)))));
        }

        private async Task<int> GetUpdatedRowIndexAsync(TValue updatedRecord)
        {
            var primaryKeys = await Parent!.GetPrimaryKeyFieldNamesAsync().ConfigureAwait(true);
            if (primaryKeys.Count > 0)
            {
                var primaryKeyValues = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (string field in primaryKeys)
                {
                    object? value = Parent.PropHelper?.GetObject(field, updatedRecord);
                    if (value == null)
                    {
                        return -1;
                    }

                    primaryKeyValues.Add(field, value);
                }

                return await Parent.GetRowIndexByPrimaryKeyAsync(primaryKeyValues).ConfigureAwait(true);
            }

            var matchingRows = Parent.Rows.Where(row => row.IsDataRow && (row.EditedData ?? row.Data) is TValue record &&
                AreRecordValuesEqual(updatedRecord, record)).ToList();
            return matchingRows.Count == 1 ? matchingRows[0].Index ?? -1 : -1;
        }

        private bool AreRecordValuesEqual(TValue left, TValue right)
        {
            return GridUtils.GetColumns(Parent!).Where(column => !string.IsNullOrEmpty(column.Field))
                .All(column => Equals(
                    Parent!.PropHelper?.GetObject(column.Field!, left),
                    Parent.PropHelper?.GetObject(column.Field!, right)));
        }

        private void OnToolPanelEditValidation(ValidationResult _)
        {
            StateHasChanged();
        }

        private void ShowEditValidationMessage(string field, bool isValid, string message)
        {
            if (_editContext == null || _editDraft == null)
            {
                return;
            }

            var identifier = _editContext.Field(field);
            _editValidationMessages?.Clear(identifier);
            if (!isValid)
            {
                _editValidationMessages?.Add(identifier, message);
            }
            _editContext.NotifyValidationStateChanged();
        }

        private IReadOnlyList<string> GetEditFieldValidationMessages(GridColumn column)
        {
            if (_editContext == null || string.IsNullOrEmpty(column.Field))
            {
                return Array.Empty<string>();
            }

            return _editContext.GetValidationMessages(_editContext.Field(column.Field))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private async Task OnColumnToggleAsync(GridColumn column, bool show)
        {
            if (!show && IsColumnToggleDisabled(column))
            {
                return;
            }
            string[] uids = new[] { column.Uid };
            if (show)
            {
                await Parent!.ShowColumnsAsync(uids, "Uid").ConfigureAwait(true);
            }
            else
            {
                await Parent!.HideColumnsAsync(uids, "Uid").ConfigureAwait(true);
            }
        }

        private async Task OnButtonClickAsync(ToolPanelDescriptor panel)
        {
            if (OpenedPanel == panel)
            {
                await CloseAsync().ConfigureAwait(true);
            }
            else
            {
                await OpenAsync(panel).ConfigureAwait(true);
            }
        }

        private async Task OnStripKeyDownAsync(KeyboardEventArgs args)
        {
            if (_panels.Count == 0 || (args.Key != "ArrowDown" && args.Key != "ArrowUp" && args.Key != "Home" && args.Key != "End"))
            {
                return;
            }
            int current = OpenedPanel != null ? _panels.IndexOf(OpenedPanel) : -1;
            int next = args.Key switch
            {
                "Home" => 0,
                "End" => _panels.Count - 1,
                "ArrowDown" => (current + 1) % _panels.Count,
                _ => current <= 0 ? _panels.Count - 1 : current - 1
            };
            await OpenAsync(_panels[next]).ConfigureAwait(true);
        }

        private async Task OnKeyDownAsync(KeyboardEventArgs args)
        {
            if (args.Key == "Escape" && OpenedPanel != null)
            {
                await CloseAsync().ConfigureAwait(true);
            }
        }

        internal async Task<bool> OpenAsync(ToolPanelDescriptor panel)
        {
            if (OpenedPanel == panel)
            {
                return true;
            }
            var previousPanel = OpenedPanel;
            var events = Parent!.GridEvents;
            if (events?.ToolPanelOpen.HasDelegate == true)
            {
                var args = new ToolPanelEventArgs
                {
                    PanelId = panel.Id,
                    Type = panel.Type,
                    PreviousPanelId = previousPanel?.Id,
                    Parent = Parent
                };
                await events.ToolPanelOpen.InvokeAsync(args).ConfigureAwait(true);
                if (args.Cancel)
                {
                    return false;
                }
            }
            OpenedPanel = panel;
            _searchText = string.Empty;
            _filterSearchText = string.Empty;
            _focusPanelOnRender = true;
            _focusTabListOnRender = false;
            SyncEditFormWithSelection();
            await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
            if (events?.ToolPanelOpened.HasDelegate == true)
            {
                await events.ToolPanelOpened.InvokeAsync(new ToolPanelStateEventArgs
                {
                    PanelId = panel.Id,
                    Type = panel.Type,
                    PreviousPanelId = previousPanel?.Id,
                    Parent = Parent
                }).ConfigureAwait(true);
            }
            return true;
        }

        internal async Task<bool> CloseAsync(bool returnFocus = true)
        {
            var panel = OpenedPanel;
            if (panel == null)
            {
                return true;
            }
            var events = Parent!.GridEvents;
            if (events?.ToolPanelClose.HasDelegate == true)
            {
                var args = new ToolPanelEventArgs { PanelId = panel.Id, Type = panel.Type, Parent = Parent };
                await events.ToolPanelClose.InvokeAsync(args).ConfigureAwait(true);
                if (args.Cancel)
                {
                    return false;
                }
            }
            OpenedPanel = null;
            _focusPanelOnRender = false;
            _focusTabListOnRender = returnFocus;
            await Parent.CallStateHasChangedAsync().ConfigureAwait(true);
            if (events?.ToolPanelClosed.HasDelegate == true)
            {
                await events.ToolPanelClosed.InvokeAsync(new ToolPanelStateEventArgs
                {
                    PanelId = panel.Id,
                    Type = panel.Type,
                    Parent = Parent
                }).ConfigureAwait(true);
            }
            return true;
        }

        internal async Task OpenByIdAsync(string panelId)
        {
            var panel = _panels.FirstOrDefault(item => item.Id == panelId);
            if (panel != null)
            {
                await OpenAsync(panel).ConfigureAwait(true);
            }
        }

        internal async Task ToggleSideBarAsync(bool? show)
        {
            bool next = show ?? !IsSideBarVisible;
            if (next == IsSideBarVisible)
            {
                return;
            }
            if (!next && OpenedPanel != null && !await CloseAsync(false).ConfigureAwait(true))
            {
                return;
            }
            IsSideBarVisible = next;
            _focusTabListOnRender = false;
            await Parent!.CallStateHasChangedAsync().ConfigureAwait(true);
        }

    }
}
