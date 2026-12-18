# Smart device identification (test build)

The application remains passive: no COM opens, commands, registry writes or driver changes.

- Main view and Diagnostics show the category, confidence and original Windows name. Generic adapters and keyboard interfaces are not evidence of the attached POS equipment.
- Expand Details / Hardware details for instance, VID/PID, hardware IDs, manufacturer, bus description, class, container, location, parent and a USB serial candidate if Windows reports a unique physical USB instance.
- Identify device: only on an idle register, capture the baseline, unplug one device, detect removal, reconnect to the same socket and detect return. Select the exact returned COM/node, choose a category and name, then confirm. Multiple returned nodes require manual selection. Different instance IDs are deliberately not guessed. Direct RS232 equipment can remain invisible to this method; use manual identification.
- Set identification on an individual card to label or correct it. Only mapped present COM nodes can be edited on the main view. Remove saved identification removes the instance and matching model rule, if present.
- Catalog defaults to %LOCALAPPDATA%/GTEX/POS Assistant/devices.json. To use a portable catalog, copy this file next to the executable before launch (directory must be writable). Instance rules are scoped by computer name and Windows instance; they can describe an adapter/socket rather than a physical unit, so verify after equipment changes. Model rules require an explicit equipment bus description plus VID/PID; they remain suggestions on other units. Do not share catalogs containing private workstation identifiers beyond the organization.
- The existing live monitor remains intact; guided identification uses explicit snapshots to avoid transient PnP changes. Container IDs are displayed for correlation; separate nodes are not automatically merged.
- Installer, version and packaging scripts are unchanged.

Validation: run Core checks and desktop build; manually test two similar USB serial bridges, unplug/replug, restart persistence, scanner HID, keyboard, ambiguous nodes, disconnected/unmapped COM, and a malformed/unwritable catalog.