# UI design system

Inspired by the KiabiShip shared UI approach and approved dark device-card reference.

- `Themes/DesignTokens.axaml`: dark canvas, surface/inset/hover/pressed, borders, text, connected/warning/focus and Fluent dropdown state brushes.
- `Styles/SharedControls.axaml`: shared control sizes, spacing, typography, card and state styles. Use dynamic resources, not view-local hex colors.
- `Controls/PosControls.cs`: PosButton (compact/icon variants), PosComboBox, PosMenuItem (ComboBoxItem), PosTextBox and PosCheckBox. Native Fluent templates retain keyboard and accessibility behavior; popup palette centralized.
- `Controls/DeviceCard`: name, first installation, last arrival, status, prominent COM, copy action, expandable diagnostics. Expanded state retained for devices across filtering/refresh while the device exists in the snapshot.
- MainWindow composes controls, handles discovery lifecycle, copy and list reconciliation; Core and Windows discovery are unchanged.

## Visual and behavior checks
- Dark mode, no white popup surfaces; dropdown hover/selected and keyboard focus readable.
- Buttons and inputs share spacing, radius and visual states; copy icon and labels accessible.
- At minimum window width, long names wrap and list scrolls; no table or horizontal scrolling.
- All five filters, four sorts, dynamic search, counts, per-card copy and details work.
- Unmapped state distinct from connected; unknown date remains unknown.
- Auto refresh does not collapse details or rebuild unchanged cards; scan failure preserves previous data.
- Windows build and core checks in Desktop CI; human visual and physical hardware checks remain required.

## Interaction and window chrome

- Dropdown popup uses a 6 DIP vertical gap, padded rounded menu and shared item theme; selected item stays stable on hover. Native keyboard navigation is retained.
- Buttons, enabled dropdowns/items and checkboxes use Hand; text fields use I-beam, disabled actions Arrow. Noninteractive card surfaces do not advertise clickability. Input hover uses a subtle border; focus remains visibly distinct.
- PosTitleBar replaces the visible Windows title bar with a shared dark header, caption buttons and OS-managed drag area. Native frame is retained via extended client area / NoChrome; ShellLayout follows OffScreenMargin. Close hover uses semantic red.
- Verify Windows minimize/taskbar restore, maximize/restore including double-click, close/Alt+F4, drag, edge/corner resizing, maximized bounds at different DPI and monitors. Native Windows 11 maximize-hover Snap Layouts may not be available on the custom button. Verify popup gap when opening above or below, keyboard selection and focus, disabled cursors, and hover on all shared controls.

## Responsive diagnostic and main layout

- Main content stretches to available window width with existing outer margins; no desktop max-width cap. Dropdown sort labels use direction arrows and wider sort field to fit at supported minimum width.
- Shared PosTitleBar mirrors the owning Window.Title (including changes), so diagnostics and the main window use the same chrome without duplicate components.
- Diagnostics uses a dedicated scrollbar gutter and wider unconstrained right metadata column; mapping and dates remain readable without overlay. Verify at minimum width and maximized with a visible scrollbar and long device names.
- Diagnostics defaults to last arrival newest; first-install date has separate sort options and unknown timestamps remain last. Search and Issues only compose with all sorts.

## Diagnostics window palette

The Diagnostics window imports Themes/DiagnosticsTokens.axaml into its own resources only. The lighter graphite canvas, cards, control states and muted text reuse existing shared resource keys and styles. A non-interactive one-DIP outline marks the visible client bounds. The main window remains on the default dark palette. Verify both windows when overlapped, the diagnostics dropdown popup, contrast, focus, resizing and maximized bounds on Windows; no functional behavior changes.
