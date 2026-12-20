---
name: Conduit
description: A forensic workflow orchestrator drawn as a movement score — fill before colour, hairlines instead of shadows, square corners throughout.
world: "notation-diagram-systems-labanotation"
colors:
  paper: "#f7f6f3"
  sheet: "#ffffff"
  margin: "#efeee9"
  band: "#e3e3e0"
  rule: "#d8d7d0"
  rule-2: "#b4b3aa"
  ink: "#121212"
  ink-2: "#3f3f3a"
  ink-3: "#65655f"
  red: "#a8102a"
  red-ink: "#ffffff"
  red-wash: "#f6e7ea"
  selection: "#d9e8dd"
typography:
  display:
    fontFamily: "Archivo, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "25px"
    fontWeight: 600
    lineHeight: 1
    letterSpacing: "-.04em"
    fontFeature: "tabular-nums"
  headline:
    fontFamily: "Archivo, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "21px"
    fontWeight: 600
    lineHeight: 1.25
    letterSpacing: "-.022em"
  title:
    fontFamily: "Archivo, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "15px"
    fontWeight: 600
    letterSpacing: "-.022em"
  body:
    fontFamily: "Archivo, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "13.5px"
    fontWeight: 400
    lineHeight: 1.55
    fontFeature: "tabular-nums"
  label:
    fontFamily: "Barlow Condensed, Archivo Narrow, Segoe UI, sans-serif"
    fontSize: "11px"
    fontWeight: 700
    letterSpacing: ".13em"
  mono:
    fontFamily: "JetBrains Mono, Cascadia Code, Consolas, monospace"
    fontSize: "12px"
    fontWeight: 400
    lineHeight: 1.75
rounded:
  square: "0"
spacing:
  s1: "4px"
  s2: "8px"
  s3: "12px"
  s4: "16px"
  s5: "24px"
  s6: "36px"
  s7: "56px"
components:
  button:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.square}"
    padding: "6px 13px"
    typography: "{typography.body}"
  button-hover:
    backgroundColor: "{colors.band}"
    textColor: "{colors.ink}"
  button-primary:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.paper}"
    rounded: "{rounded.square}"
    padding: "6px 13px"
  button-primary-hover:
    backgroundColor: "{colors.ink-2}"
    textColor: "{colors.paper}"
  button-danger:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.red}"
    rounded: "{rounded.square}"
    padding: "6px 13px"
  button-danger-hover:
    backgroundColor: "{colors.red-wash}"
    textColor: "{colors.red}"
  button-ghost:
    backgroundColor: "transparent"
    textColor: "{colors.ink-2}"
    rounded: "{rounded.square}"
    padding: "6px 13px"
  button-sm:
    padding: "3px 9px"
  input:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.square}"
    padding: "6px 9px"
    typography: "{typography.body}"
  card:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.square}"
    padding: "16px"
  nav-item:
    backgroundColor: "transparent"
    textColor: "{colors.ink-2}"
    rounded: "{rounded.square}"
    padding: "6px 8px"
  nav-item-active:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.paper}"
  pill:
    backgroundColor: "transparent"
    textColor: "{colors.ink}"
    typography: "{typography.label}"
    rounded: "{rounded.square}"
  tag:
    backgroundColor: "transparent"
    textColor: "{colors.ink-3}"
    rounded: "{rounded.square}"
    padding: "0 5px"
  score-block:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.ink}"
    rounded: "{rounded.square}"
    padding: "5px 8px"
  score-block-ok:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.paper}"
  score-block-bad:
    backgroundColor: "{colors.sheet}"
    textColor: "{colors.red}"
---

# Design System: Conduit

## Overview

**Creative North Star: "The Movement Score"**

Conduit is drawn, not dashboarded. A run is a dependency graph levelled into stages, and
the system's whole job is to let an examiner read its shape before reading a word: time
runs up the page, a block's height is its exact duration on one scale shared by the run,
and blocks side by side ran at the same time. Everything else in the interface — the rail,
the tables, the canvas, the controls — is the same notation applied at smaller sizes, so a
mark never means one thing in the score and another in a table.

The ground is score paper (#f7f6f3) with the staff field raised on plain white, hairlines
at #d8d7d0 dividing everything, ink at #121212 carrying the weight, and exactly one red
(#a8102a) reserved for failure. Density is high and deliberate: 13.5px body on a 4/8/12/16/
24/36/56 rhythm, square corners everywhere, no shadow except on overlays. The dark variant
("smoked") is the same score on an inverted ground for a lab bench with the lights down —
identical fills, identical rules, not a second design.

Two product facts set the system's hardest rule. These CLI tools report findings through
their exit codes, so a scan that exits 1 has worked and found something, which is not a
failure; and a run may be printed into a case file in black and white. So status is carried
by **fill** — solid, 45° hatch, vertical bars, dotted, dashed-open, red hatch — before it is
carried by colour, and the printed drawing says exactly what the screen one says.

**Key Characteristics:**

- Fill-first status notation, legible in monochrome and at swatch size
- Square corners throughout; no radius token exists above 0
- Hairline rules instead of elevation; a single lift shadow, on overlays only
- Three type roles with hard boundaries: Archivo, Barlow Condensed 700, JetBrains Mono
- Exactly one red, meaning failure and nothing else
- Self-hosted faces, because a lab machine may have no route to a font CDN
- Light ("paper") is the default; dark ("smoked") is the same score inverted

## Colors

A warm paper ground with a near-black ink and a single alarm colour; everything between is
a neutral step on the same warm axis.

### Primary
- **Ink** (`#121212`): the drawing colour. Rules that divide a header from a page, the
  staff spine, every block border, the solid "succeeded" fill, the filled active rail item,
  the primary button, and all hatch strokes. Ink is the accent here; there is no brand hue.

### Secondary
- **Failure Red** (`#a8102a`): failure, and only failure. Failed blocks (2px border plus a
  45° red hatch at .85 opacity), the failed count in the tally, OnFailure edges on the
  canvas, the error console, the danger button's text and border. Never decorative, never a
  warning, never a highlight.
- **Red Wash** (`#f6e7ea`) and **Red Ink** (`#ffffff`): the quiet ground and knockout that
  accompany Failure Red on banners, hover states and error consoles.

### Neutral
- **Paper** (`#f7f6f3`): the page itself, and the knockout colour on filled ink.
- **Sheet** (`#ffffff`): the staff field and every panel — a sheet laid on the page.
- **Margin** (`#efeee9`): the left rail, the counts column, the legend, command and console
  blocks. The annotation margin, wherever it appears.
- **Band** (`#e3e3e0`): the beat in progress — button hover, running-block ground, selected
  canvas node, the `pill-accent` attribute chip.
- **Rule** (`#d8d7d0`): the hairline. Panel borders, table row dividers, bar lines between
  stages, the canvas grid.
- **Heavy Rule** (`#b4b3aa`): control borders, input strokes, scrollbar thumb, dashed
  borders on skipped and pending blocks.
- **Ink 2** (`#3f3f3a`) and **Ink 3** (`#65655f`): body-secondary and marginal text. Ink 3
  carries every count numeral and annotation label at 5.4:1 on paper.
- **Selection** (`#d9e8dd`): `::selection` only — a pale sage so selected text does not read
  as a status fill.

### Named Rules

**The Fill-Before-Colour Rule.** Status is notated by fill first and colour second. Six
fills, and no state may be introduced without one: solid ink (succeeded), 45° ink hatch
(succeeded with a non-zero exit — a finding), vertical ink bars (running), dotted on a
dashed border (skipped by condition), empty on a dashed border (not started), red 45° hatch
on a 2px red border (failed). Converted to greyscale, every state must still be
distinguishable. Running uses vertical bars rather than a second diagonal hatch precisely
because two hatch pitches do not read apart at 24×15px legend size.

**The One Red Rule.** `#a8102a` (smoked: `#e8536a`) exists once in the system and means
failure. A warning, a finding, a dry run and a non-zero exit all get an ink treatment, not
a second colour. If a new state needs attention, it gets a fill, not a hue.

**The Same Mark Everywhere Rule.** The fill vocabulary of the score is the fill vocabulary
of the status pills, the timeline dots, the canvas node strokes and the reconnect modal's
waiting animation. A mark invented for one surface is a bug.

## Typography

**Display / Body Font:** Archivo (with Segoe UI, system-ui, -apple-system, sans-serif)
**Label Font:** Barlow Condensed 700 (with Archivo Narrow, Segoe UI, sans-serif)
**Mono Font:** JetBrains Mono (with Cascadia Code, Consolas, monospace)

All three are self-hosted woff2 with explicit latin / latin-ext unicode ranges: a lab
machine may have no route to a font CDN, and a fallback face would change every column
width in the score. Tabular figures are on at the root (`font-variant-numeric:
tabular-nums`), so numerals in the tally, the counts column and every table align.

**Character:** Archivo is neutral, tightly tracked (-.022em on headings, -.04em on the
tally numeral) and does the reading. Barlow Condensed 700, uppercase at .13em, is the
engraver's annotation hand — it labels, it never speaks. JetBrains Mono is evidence: the
exact command issued, paths, exit codes, durations.

### Hierarchy
- **Display** (600, 25px, line-height 1, -.04em): the tally numerals only — elapsed,
  stages, invocations, counts. Drops to 21px under 960px.
- **Headline** (600, 21px, -.022em): the page title in the ruled header. 18px under 960px.
- **Title** (600, 15px / 14px in panel heads, -.022em): panel and section headings.
- **Body** (400, 13.5px, 1.55): all prose, navigation items, table cells. Empty-state
  paragraphs are capped at 54ch.
- **Label** (Barlow Condensed 700, 11px, uppercase, .13em, Ink 3): counts, column heads,
  staff labels, rail section heads, form labels (10.5em at .13em), status pills, legend
  heads, the brand subtitle (400 at .15em, 10.5px).
- **Mono** (400, 12px / 11.5px in consoles, 1.75): commands, paths, exit codes, block meta,
  counts-column numerals, tags, node badges.

### Named Rules

**The Three Voices Rule.** Archivo reads, Barlow Condensed labels, JetBrains Mono records.
A string that is neither a label nor a machine fact is set in Archivo. Nothing else enters
the system; a fourth face would be a fourth voice with nothing to say.

**The Annotation-Never-Prose Rule.** The condensed uppercase voice is reserved for marginal
annotation — a count, a column head, a staff label, a status word. It is never used for a
sentence, a button, a heading, or a decorative line above a heading. Uppercase letterspaced
type in this system is a notation mark, not an emphasis device.

**The Tabular Figure Rule.** Numerals are tabular everywhere (root and inputs). A duration
that shifts its own column as it ticks is a defect.

## Layout

A fixed 206px left rail on the margin tint, sticky at full viewport height and hairline-
ruled on its right edge, with the current page drawn as a filled ink block rather than an
indicator bar. The main column is a sticky header (min 61px) ruled off in **solid ink** —
the one full-ink horizontal rule in the chrome — over a 24px-padded page, optionally capped
at 1180px (`.page-narrow`).

Spacing is a 7-step scale: 4 / 8 / 12 / 16 / 24 / 36 / 56px. 24px separates major blocks,
16px is panel padding, 12px and 8px are the internal rhythm, 4px is hairline adjustment.
Grids are intrinsic: `auto-fit, minmax(230px, 1fr)` for three-up, `minmax(330px, 1fr)` for
two-up, 16px gutters.

The designer is a three-column grid at 206px / fluid / 318px filling the viewport below the
header, with an authored SVG canvas of 2200×1400px ruled at 28px intervals — score paper.

**Responsive (single breakpoint, 960px):** the rail narrows to 78px and stacks icon over a
condensed uppercase label — unlabelled icons are not navigation, and dropping the condensed
voice here would leave the viewport without one of the system's three type roles. The
header wraps with the title first, the tally becomes one horizontally scrolling ruled row
(never a half-collapsed tile grid), the score legend is dropped and the counts column
narrows to 58px, page padding drops to 16px.

### Named Rules

**The Ruled Row Rule.** Summary counts are set as one ruled row of annotations — numeral
beside its condensed uppercase label, divided by hairlines, topped by a solid ink rule —
never as a row of padded stat tiles. At narrow widths the row scrolls; it does not reflow
into cards.

## Elevation & Depth

The system is flat. Depth is carried entirely by hairline rules, by the warm-neutral
ladder (margin → paper → sheet), and by weight of rule: a hairline (#d8d7d0) divides,
a heavier rule (#b4b3aa) bounds a control, and a solid ink rule separates the header from
the page and a table head from its body. Panels are sheets laid on the page, not cards
lifted off it.

Exactly one shadow token exists, and it appears only on content that floats over the page:
the command-preview overlay card and the reconnect modal. Both also carry a scrim
(`color-mix(in srgb, var(--ink) 48%, transparent)` / `rgba(18,18,18,.48)`).

### Shadow Vocabulary
- **Lift** (`box-shadow: 0 2px 3px rgba(18,18,18,.05), 0 14px 34px rgba(18,18,18,.12)`;
  smoked: `0 2px 3px rgba(0,0,0,.5), 0 16px 40px rgba(0,0,0,.55)`): overlays only.

### Named Rules

**The Overlay-Only Shadow Rule.** `--lift` is the system's only shadow and it is permitted
only on something covering the page. A panel, a card, a block, a button or a pill that
casts a shadow is wrong; give it a hairline instead.

**The Weight-Not-Depth Rule.** Hierarchy between two adjacent surfaces is expressed by the
weight of the rule between them, not by raising one of them.

## Shapes

Square corners throughout — `--rounded.square` is `0` and there is no other value. A score
has no rounded corners, so neither do panels, buttons, inputs, pills, blocks, canvas nodes
(`rx="0"`), badges, the scrollbar thumb or the modal.

Borders are the primary form device and they are load-bearing: 1px hairline for panels,
tables and bar lines; 1px heavy rule for inputs and controls; 1.2–1.4px for pills, legend
swatches, timeline dots and canvas ports; 1.3px for score blocks and node bodies; 2px red
for a failed block; 2.4px for a selected node. Dashed borders are a notation, not decoration:
`stroke-dasharray` and `border-style: dashed` mark a skipped step, a pending step, an armed
port, an unvalidated node and an OnFailure / Always edge.

Geometry is rectangular everywhere, including the brand mark: three 9×12.8 blocks — solid,
hatched, dashed-open — which is the status vocabulary itself, authored inline as SVG.

### Named Rules

**The Square Rule.** No radius, anywhere, at any size. If a shape needs to feel softer,
it needs a lighter rule, not a rounded corner.

**The Dash-Means-Conditional Rule.** A dashed outline always means "this did not run, or
may not run": skipped, pending, conditional edge, armed port. It is never a style choice.

## Components

### Buttons
- **Shape:** square (0), 1px solid ink border, 6px 13px padding, 600 12.5px Archivo.
- **Default:** sheet ground, ink text; hover fills band (#e3e3e0), active fills rule.
- **Primary:** ink ground, paper text; hover drops to Ink 2. One per header — the single
  most likely next action.
- **Danger:** sheet ground, red text and red border; hover fills red wash.
- **Ghost:** transparent border and ground, Ink 2 text; hover fills band. Used for icon-only
  back links and the theme toggle.
- **Small:** 3px 9px, 11.5px. **Disabled:** opacity .4.
- **Icons:** authored inline SVG at 14px (15px in the rail), stroked in currentColor. Never
  a glyph font, never an emoji.

### Inputs / Fields
- **Style:** sheet ground, 1px heavy-rule border, square, 6px 9px, 13px Archivo with
  tabular figures. Textareas switch to JetBrains Mono 12px, min-height 64px, vertical resize
  only.
- **Focus:** border goes to ink plus an inset 2px ink underline (`box-shadow: inset 0 -2px 0`)
  — a ruled baseline, not a glow.
- **Label:** condensed uppercase 10.5px at .13em in Ink 3, 3px above the field. Hints are
  11.5px Ink 3 below.

### Cards / Containers
- **Corner Style:** square (0). **Background:** sheet. **Border:** 1px hairline.
- **Head:** 8px/16px, hairline-ruled below, 14px title left and controls right.
- **Body:** 16px, or flush (0) when it holds a table.
- **Shadow:** none. See Elevation & Depth.

### Navigation
- Rail on the margin tint; condensed uppercase section heads (Operate / Build /
  Infrastructure); items are 13.5px 500 Ink 2 with a 15px inline SVG icon and 10px gap.
- **Hover:** band ground, ink text. **Active: a filled ink block** with paper text — the way
  a held position is a filled block in the score, never a left edge bar.
- **Under 960px:** icon over a 9.5px condensed uppercase label, centred, hairline-ruled
  between sections.

### Status Pills
- Condensed uppercase 11px at .11em, preceded by a 13px square mark with a 1.2px ink border
  carrying the state's fill. `pill-accent` is the exception: an attribute ("Dry run",
  "Required"), set as a band-filled chip with **no mark at all**, because an attribute has no
  status to disagree with.

### Tables
- Hairline-ruled rows, no vertical rules, no zebra. Sticky heads in condensed uppercase on a
  sheet ground above a **solid ink** bottom rule. Numeric columns are right-aligned
  JetBrains Mono 12px. Row hover tints to margin.

### The Score (signature component)
The page's primary drawing and the system's reason for existing.

- **Frame:** sheet ground, 1px hairline, min-height 340px; a 86px margin-tinted counts
  column (58px under 960px), the staff, and a 208px margin-tinted legend (dropped under
  960px).
- **Time runs upward** (`flex-direction: column-reverse`), labelled by a condensed uppercase
  "TIME" with an inline arrow glyph sitting on the sheet at the top of the spine.
- **The spine:** a full-ink 1px line at 50% of the staff, floor to ceiling. It is the axis
  columns are read against, and an axis you cannot see is not an axis — it is the one place
  a hairline would be wrong.
- **Fixed lanes:** `grid-template-columns: repeat(var(--lanes), minmax(0,1fr))`, where
  `--lanes` is set from the **widest stage in the run**, so a column means the same thing
  from the bottom of the staff to the top. A one-invocation stage occupies the first lane
  rather than straddling the spine.
- **Bar lines:** a 1px hairline above each stage divides the measures; the last stage has
  none.
- **Blocks:** 1.3px ink border, square, 5px 8px. Height is duration on one shared scale
  (stage height = slowest member, floor 50px, ceiling 174px). The fill sits on a `::before`
  layer at z-index 0 and the label is knocked out of it on a sheet-coloured ground — a
  score's hatching is a ground, never something you read text through.
- **Budget hairline:** a 2px foot bar showing how much of its own stage the invocation used,
  Ink 3 (red on a failed block).
- **Selection:** picking a block drops the rest of the field to .28 opacity and outlines the
  pick with a 2px ink outline at 2px offset. The detail opens underneath, never in a drawer
  over the drawing.
- **Legend:** always present on desktop, naming all six fills in words.
- **Score strip:** the same notation compressed to a 17px row for list rows.

### Workflow Canvas
Authored SVG on a sheet ground ruled at 28px. Node bodies are square (`rx="0"`), sheet-
filled, 1.3px ink stroke, thickening to 2px on hover and 2.4px with a band fill when
selected; status restates the score's fills (band for succeeded, red stroke on red wash for
failed, 5 3 dash for running, 2 3 dash on heavy rule for skipped). Edges carry their
condition in the **dash before the colour**: OnSuccess solid ink, OnFailure `7 4` dashed in
red, Always `1.5 3.5` dotted in Ink 3, each with a matching arrow marker.

### Overlay
Fixed scrim at 48% ink over the viewport, content as a standard card at `min(900px, 100%)`,
top-aligned with 36px/16px padding, carrying `--lift` and a 140ms fade in
`cubic-bezier(.16, 1, .3, 1)`.

### Motion
Motion is minimal and functional: 120ms background/colour transitions on controls, 150ms
opacity on blocks, 140–350ms overlay entrances, and two 1.1–1.2s linear `creep` animations
that slide a hatch sideways to say "still working". Everything is suppressed under
`prefers-reduced-motion: reduce`, which disables all animation and transition globally.

## Do's and Don'ts

### Do:
- **Do** give every new status a distinct **fill** before you give it a colour, and check it
  in greyscale at 24×15px against the existing six.
- **Do** keep corners square (0) on every surface, including SVG (`rx="0"`).
- **Do** separate surfaces with hairlines (#d8d7d0), control borders with the heavy rule
  (#b4b3aa), and major zones with a solid ink rule.
- **Do** set counts, column heads, staff labels and form labels in Barlow Condensed 700
  uppercase at .13em in Ink 3.
- **Do** reserve JetBrains Mono for commands, paths, exit codes, durations and ids.
- **Do** keep numerals tabular so live-updating durations never shift their column.
- **Do** style the browser's own surfaces — `::selection`, scrollbars, `caret-color`,
  `:focus-visible` (2px solid ink at 2px offset), link underline offset — in the score's
  palette.
- **Do** author icons as inline SVG stroked in `currentColor`.
- **Do** guard every animation behind `prefers-reduced-motion: reduce`.
- **Do** make the active navigation item a filled ink block.

### Don't:
- **Don't** introduce a second accent colour, or spend `#a8102a` on anything but failure.
- **Don't** read a non-zero exit code as a failure: it gets the hatched "finding" fill, not
  the red one.
- **Don't** put a shadow on anything that is not covering the page; `--lift` is for overlays.
- **Don't** use a border radius anywhere.
- **Don't** set prose, buttons or headings in the condensed uppercase voice, and don't add a
  small uppercase line above a heading as decoration — that voice is notation only.
- **Don't** replace the ruled tally row with stat tiles, or let it reflow into cards on
  narrow viewports.
- **Don't** let a hatch run under text; knock the label out on a sheet-coloured ground.
- **Don't** open a drawer or modal over the score to show a step's detail; drop the field
  back and open it underneath.
- **Don't** use a glyph icon font, an emoji, or a raster icon.
- **Don't** let the dark variant diverge: "smoked" inverts the ground and keeps every fill,
  rule weight and mark identical.
