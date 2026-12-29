# PS5 Debug Toast V1.0 — Design System (Track 2: Branded WinUI 3)

## Mode & Archetype
- **Mode:** `Operate` (precision, scanability, honest live states, low motion).
- **Track:** Track 2 — **Branded native WinUI 3 + branded Fluent**.
- **Desktop Archetype:** **Broadcast / Console Command Desk** (not a generic sidebar + cards + table shell).
- **Theme Default:** Dark (matching dimly lit TV / dev-desk use scene), built strictly on `ThemeResource` brushes with Light and High Contrast dictionary support.

## Chrome & Surface Hierarchy
- **Window Backdrop:** `MicaBackdrop` with `Kind="BaseAlt"`.
- **Title Bar:** `ExtendsContentIntoTitleBar = true` with `SetTitleBar(AppTitleBar)` preserving native Windows 11 Snap Layouts hover. Houses app emblem, title, compact console selector (`ComboBox`), live connection/daemon pill, and Re-Probe button.
- **Navigation:** `NavigationView` (`PaneDisplayMode="Left"`, compact-friendly, `IsSettingsVisible="False"`) with 4 primary work areas:
  1. `Preset Deck`
  2. `Toast Studio`
  3. `Sequence Director`
  4. `Console & Daemon Hub`
- **Tonal Elevation (Zero CSS drop shadows, zero zero-offset glows):**
  - Window base: Mica Alt
  - Work surfaces: `LayerFillColorDefaultBrush` / `CardBackgroundFillColorDefaultBrush`
  - Hairlines: `CardStrokeColorDefaultBrush` / `DividerStrokeColorDefaultBrush`
  - Control hover/press: standard Fluent `ControlFillColorSecondaryBrush` / `ControlFillColorTertiaryBrush`
- **Corner Radii:** Window 8px (native), surfaces 8px, controls 4px, dense list rows 4px.

## Branded Palette (`Styles/BrandResources.xaml`)
| Token | Dark Value | Role |
|---|---|---|
| `BrandAccentBrush` | `#0070D1` | PlayStation-inspired cobalt primary action & active indicator |
| `BrandAccentHoverBrush` | `#2E8BFF` | Interactive highlight / focus accent |
| `BrandStageTopBrush` | `#09111F` | Top edge of the PS5 TV Notification Stage |
| `BrandStageBottomBrush` | `#12213B` | Bottom edge of the PS5 TV Notification Stage |
| `BrandToastSurfaceBrush` | `#E618202D` | Translucent PS5 overlay pill inside the TV Stage |
| `StatusOkBrush` / `StatusOkBgBrush` | `#22C55E` / `#102C1D` | Daemon live / native icon ready |
| `StatusWarnBrush` / `StatusWarnBgBrush` | `#F59E0B` / `#33240E` | Text-only fallback / offline warning |
| `StatusErrorBrush` / `StatusErrorBgBrush` | `#EF4444` / `#361518` | Failed send / stop action |
| `TrophyPlatinumBrush` | `#7DD3FC` | Platinum tier badge |
| `TrophyGoldBrush` | `#FBBF24` | Gold tier badge |
| `TrophySilverBrush` | `#CBD5E1` | Silver tier badge |
| `TrophyBronzeBrush` | `#D97736` | Bronze tier badge |

High Contrast dictionary stays clean (`<ResourceDictionary x:Key="HighContrast" />` or `SystemColor*Brush` redirects) and never sets `HighContrastAdjustment="None"`.

## Typography & Iconography
- **UI Type:** `Segoe UI Variable` (platform default in WinUI 3), scale: Page Title `SubtitleTextBlockStyle`, Section `BodyStrongTextBlockStyle`, Body `BodyTextBlockStyle`, Metadata `CaptionTextBlockStyle`.
- **Code/Data Only:** `Cascadia Mono` / `Consolas` strictly for sequence scripts, IP/port readouts, SHA-256 hashes, and raw JSON logs.
- **Icons:** `Segoe Fluent Icons` (`FontIcon`, monoline 16/20/24px). Zero emoji standing in for UI icons.

## Signature Move
The **PS5 TV Notification Stage** in `Toast Studio`: a 16:9 dark TV viewport framing the authentic top-right PlayStation overlay notification with live icon glyph, trophy tier accent, optional `InteractiveToastTemplateB` button chip, and an honest transport-fidelity badge reflecting the currently active transport (e.g., `Daemon :6969 · Native + Interactive`, `ELF :9021 · Native Icons`, or `PS5Upload · Text-Only`).

## Impeccable Craft-Floor Checklist
- Zero eyebrows/kickers above headings.
- Zero `01 / 02 / 03` decorative section numbers.
- Zero nested card-in-card walls.
- Zero one-sided colored border bars on rounded boxes.
- Zero gradient text or neon glow halos.
- ≥4.5:1 contrast for body/placeholder text, ≥3:1 for large text.
- Honest empty, loading, offline, and error states with clear recovery actions.
- Subtle native WinUI transitions only; zero decorative looping animations.
