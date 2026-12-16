# CcDataGridKit

A high-performance, general-purpose WPF `DataGrid` for .NET Framework 4.8.
It stays responsive at **500,000 rows × 30 columns**. It also provides
filtering, sorting, batch undo/redo, Excel-compatible copy/paste, and
background edit transactions that IronPython scripts can drive.

- **Filtering:** Excel-style column filter, global quick search and a filter API, computed in parallel on a background thread.
- **Undo / Redo:** cell edits, paste, fill down, clear, and row add/delete/move. One operation is one undo step, even when it covers 500k cells.
- **Clipboard:** TSV copy, cut and paste (Excel compatible), with Excel's paste rules (fill, tile, truncate). Invalid cells are skipped and reported.
- **Column types:** Text, Numeric, Hex, CheckBox, ComboBox, Button, Template.
- **Transactions:** `grid.BeginTransaction()` can run on a background thread. It shows a cancelable busy overlay and rolls back automatically on failure.
- **Validation:** reject invalid values or mark them, per column.
- **Other features:** CSV import/export, layout save/restore, dirty tracking, English and Traditional Chinese UI.
- **Theming:** an optional MaterialDesignInXamlToolkit 5.3 adapter.
- **Dependencies:** none for the core library.

## Requirements

- .NET Framework 4.8
- Visual Studio 2017 or later. The projects use the old-style csproj format, C# 7.3 and `packages.config`.
- x64 (AnyCPU with *Prefer 32-bit* off) is recommended for large data sets.

## Solution layout

| Project | Description |
|---|---|
| `CcDataGridKit` | Core library (no external dependencies) |
| `CcDataGridKit.MaterialDesign` | Optional theme adapter for MaterialDesignThemes / MaterialDesignColors 5.3.0 |
| `CcDataGridKit.Demo` | Demo app: 500k rows, feature toggles, theme and language switch, CSV, performance panel, IronPython console |
| `CcDataGridKit.Tests` | MSTest 2.2.10 unit tests |

## Getting started

Reference `CcDataGridKit.dll`, then add the grid. The XAML namespace is `urn:ccdatagridkit`.

```xml
<Window xmlns:cc="urn:ccdatagridkit" ...>
    <cc:CcDataGrid x:Name="Grid" Source="{Binding Rows}"
                   ShowColumnFilter="True" ShowQuickSearch="True" AllowSorting="True">
        <cc:CcDataGrid.Columns>
            <cc:CcTextColumn     Field="Name"     Header="Name" Width="120" />
            <cc:CcNumericColumn  Field="Price"    Header="Price" Format="N2" Min="0" CanSort="True" />
            <cc:CcNumericColumn  Field="Address"  Header="Address" />
            <cc:CcHexColumn      Field="Address"  Key="Address.Hex" Header="Address (hex)" />
            <cc:CcCheckBoxColumn Field="Enabled"  Header="Enabled" />
            <cc:CcComboBoxColumn Field="Status"   Header="Status" />   <!-- enum: items generated automatically -->
        </cc:CcDataGrid.Columns>
    </cc:CcDataGrid>
</Window>
```

`Source` accepts any `IList` of rows. Rows can be:

- **POCOs:** use `INotifyPropertyChanged` when changes made outside the grid should show up. Properties are read and written through compiled expression accessors.
- **Dynamic rows:** a `CcDynamicSchema` plus `CcDynamicRow` (`object[]` storage), for schemas only known at run time.

```csharp
var schema = new CcDynamicSchema(new[]
{
    new CcDynamicField("Name", typeof(string)),
    new CcDynamicField("Value", typeof(int)),
});
Grid.Schema = schema;
Grid.Source = new ObservableCollection<CcDynamicRow> { schema.NewRow("a", 1), schema.NewRow("b", 2) };
```

Several columns can point to the same field. For example, a decimal and a hexadecimal view of one value.
Undo is recorded per field, not per column.

## Column types

| Column | Notes |
|---|---|
| `CcTextColumn` | Plain text |
| `CcNumericColumn` | `Format`, `Min`, `Max`. Parsing accepts thousands separators, currency and percent text. |
| `CcHexColumn` | `Prefix` (default `0x`), `PadWidth` (`null` = pad to type width, `0` = no padding, `N` = N digits, never truncates) and `UpperCase`. Negative values are shown as two's complement. Accepts `0x1F`, `1F`, `0X1f` and `1Fh`. |
| `CcCheckBoxColumn` | `bool` / `bool?`. `TrueStrings` and `FalseStrings` control how pasted text is read. |
| `CcComboBoxColumn` | `ItemsSource`, per-row `ItemsSourceSelector`, automatic enum items (honors `[Description]`), `DisplayMemberPath`, `SelectedValuePath` |
| `CcButtonColumn` | `Command` (the parameter is the row), `Content` / `ContentPath`, `IsEnabledPath`. Not part of undo, clipboard, filter or sort. |
| `CcTemplateColumn` | `CellTemplate` (DataContext = row) and `CellEditingTemplate` (DataContext = `CcCellEditContext`; bind editors to `Value`) |

Common column properties:

- `Field` and `Key`.
- `ClipboardMode`: `CopyAndPaste`, `CopyOnly` or `None`.
- `CanFilter` (default `true`) and `CanSort` (default `false`).
- `Formatter`, `Parser` and `Validator` (`(value, row) => error or null`).
- `ValidationMode`: `Reject` or `Mark`.
- `IsVisible`.

Columns can also be generated from attributes (`[CcColumn]`, `[CcHex]`, `[CcColumnIgnore]`) by setting `GenerateColumnsFromAttributes="True"`.

## Edit transactions (and IronPython)

Changes made through a transaction form a single undo step. A transaction can run on a background thread.
While it runs, the grid shows a busy overlay with a Cancel button and blocks user edits.
If the transaction is disposed without `Commit()`, every change is rolled back.

```csharp
await Task.Run(() =>
{
    using (CcEditTransaction tx = Grid.BeginTransaction())
    {
        foreach (var row in rows)
        {
            if (tx.IsCancellationRequested) return;      // rolled back on Dispose
            tx.Set(row, "Quantity", (int)tx.Get(row, "Quantity") + 1);
        }
        tx.Commit();
    }
});
```

The same API from IronPython. The demo passes `grid` and `visible` into the script scope:

```python
with grid.BeginTransaction() as tx:
    n = visible.Count
    for i in range(n):
        if tx.IsCancellationRequested:
            break
        row = visible[i]
        tx.Set(row, 'Quantity', tx.Get(row, 'Quantity') + 1)
        if i % 10000 == 0:
            tx.ReportProgress(float(i) / n, 'Updating %d / %d' % (i, n))
    else:
        tx.Commit()          # an exception or a missing Commit() rolls everything back
```

Only one transaction can be active at a time. Changes made to the data outside the grid API clear the undo history and raise `UndoHistoryCleared`.

## Filtering and sorting

- **API:** `Grid.Filters` (`CcFilterDescriptor`), `SetColumnFilter`, `QuickSearchText`, `CustomFilter`, `SortBy` and `ClearSort`.
- **Operators:**
  - Text operators (contains, starts with, …) match the displayed text.
  - Comparison operators (`=`, `>`, between, …) match raw values. The operand is parsed by the column's parser.
- **Reapplying:** the grid does not re-filter or re-sort after edits. Call `ReapplyFilter()` or use the toolbar button.
- **Visible rows only:** batch operations (paste, fill down, Ctrl+A) apply only to the visible rows, in view order.

## Material Design

Reference `CcDataGridKit.MaterialDesign.dll`. Then merge its dictionary **after** the MaterialDesign dictionaries:

```xml
<Application.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <materialDesign:BundledTheme BaseTheme="Light" PrimaryColor="Indigo" SecondaryColor="Amber" />
            <ResourceDictionary Source="pack://application:,,,/MaterialDesignThemes.Wpf;component/Themes/MaterialDesign3.Defaults.xaml" />
            <ResourceDictionary Source="pack://application:,,,/CcDataGridKit.MaterialDesign;component/Themes/MaterialDesign.xaml" />
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</Application.Resources>
```

All brushes are `DynamicResource` references to `MaterialDesign.Brush.*`, so runtime Light/Dark switches apply.
Without the adapter, override the `CcResourceKeys` brushes or set the grid's brush properties directly
(`SelectionBackground`, `HeaderBackground`, `GridLineBrush`, …).

## Keyboard

The shortcuts follow Excel:

- **Editing:**
  - Typing replaces the cell; `F2` or a double-click edits the existing content.
  - `Esc` cancels an edit.
  - `Delete` clears cells (`AllowClearCells`), or deletes rows when whole rows are selected (`AllowDeleteRows`).
  - `Space` toggles the selected check boxes.
  - `Alt+↓` opens a combo box.
- **Navigation:**
  - `Enter` / `Shift+Enter` move down and up.
  - `Tab` / `Shift+Tab` move right and left, skipping read-only and button columns.
  - `Ctrl+Home` / `Ctrl+End` jump to the first and last cell.
- **Commands:**
  - `Ctrl+C` / `Ctrl+X` / `Ctrl+V`: copy, cut, paste.
  - `Ctrl+Z` undo; `Ctrl+Y` or `Ctrl+Shift+Z` redo.
  - `Ctrl+D` fill down; `Ctrl+A` select all visible rows.

All shortcuts are `CcCommands` routed commands bound through instance `InputBindings`, so they can be rebound or removed.

## Defaults

Most UI features are off by default and enabled per grid:

| Property | Default |
|---|---|
| `AllowClearCells`, `AllowDeleteRows`, `AllowAddRows`, `AllowRowReorder` | `false` |
| `AllowSorting` (and `CcColumn.CanSort`) | `false` |
| `AllowColumnResize`, `AllowColumnReorder` | `false` |
| `ShowColumnFilter`, `ShowQuickSearch`, `ShowColumnChooser` | `false` |
| `ShowContextMenu`, `ShowStatusBar` | `true` |
| `MaxUndoSteps` / `MaxUndoCells` | `30` / `5,000,000` |
| `CopyCellLimit` | `1,000,000` (raises the cancelable `CopyLimitExceeding`) |
| `RowHeight` | `26` (fixed, required for smooth virtualization) |

The `Allow*` flags only affect the UI. The API always works.

## Other features

- **CSV:** `CcCsv.Export(grid, path)` (UTF-8 with BOM) and `CcCsv.Import(grid, path)` (namespace `CcDataGridKit.IO`).
- **Layout:** `GetLayout()` / `ApplyLayout(xml)` save and restore column order, width and visibility.
- **Dirty tracking:** `IsDirty`, `MarkSaved()` and `IsDirtyChanged`. Undoing back to the save point clears `IsDirty`.
- **Localization:** the UI is in English by default. Set `CcLocalization.Culture = new CultureInfo("zh-TW")` to switch,
  or call `CcLocalization.Override(key, text)` to replace individual strings.
- **Events** (raised once per operation, on the UI thread):
  - Data changes: `DataChanged`, `RowsAdded`, `RowsRemoved`, `PasteCompleted`, `IsDirtyChanged`.
  - Undo and limits: `UndoHistoryCleared`, `UndoLimitExceeding`, `CopyLimitExceeding`.
  - View and selection: `FilterApplied`, `SortApplied`, `CcSelectionChanged`.
  - Transactions and menus: `TransactionStarted`, `TransactionEnded`, `ContextMenuBuilding`.

## Performance

The table below was measured with the demo's automated run (`CcDataGridKit.Demo.exe --smoke`) on 500,000 rows × 30 columns,
in a Release build running as 64-bit:

| Operation | POCO rows | Dynamic rows |
|---|---|---|
| Assign `Source` to first render | 0.27 s | 0.29 s |
| Scrolling (3 rows per frame) | 4.7 ms / frame | 4.8 ms / frame |
| Scrolling (random large jumps) | 25 ms / frame | 26 ms / frame |
| Column filter | 11 ms | 12 ms |
| Quick search | 0.29 s | 0.27 s |
| Sort one column | 0.29 s | 0.44 s |
| Paste 10,000 cells | 37 ms | 35 ms |
| Fill down 500,000 cells | 0.85 s | 0.90 s |
| Undo / redo 500,000 cells | 0.15 / 0.07 s | 0.21 / 0.12 s |
| Select all | 5 ms | 4 ms |
| Copy all (15 M cells) | 1.5 s | 1.5 s |

Dynamic rows use more memory than POCO rows, because `object[]` storage boxes value types.

## Building and testing

1. Open `CcDataGridKit.sln` and build. NuGet packages are restored from `packages.config`.
2. Run the unit tests in `CcDataGridKit.Tests` with the Visual Studio Test Explorer.
3. Optionally, run the end-to-end check `CcDataGridKit.Demo.exe --smoke` (add `--dynamic` for dynamic rows). It loads 500k rows,
   exercises every feature, and writes timings to `%TEMP%\CcDataGridKit.Demo.log`. The exit code is 0 when every step passes.

## License

[MIT](LICENSE) © 2026 Ninekuga
