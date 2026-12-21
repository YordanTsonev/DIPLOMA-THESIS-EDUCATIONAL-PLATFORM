# Visual design

Approved direction: **Notebook** — paper and ink. Warm off-white instead of pure white,
ink blue carrying navigation, brass ochre marking the one thing on screen that is urgent.

Mockups: https://claude.ai/artifact/Uctv28VSdxbyQuqjzm5gra

The current Angular frontend is a logic harness. This document is the target it will be
rebuilt against; nothing here is implemented yet.

## Tokens

| Token | Value | Use |
| --- | --- | --- |
| `--ink` | `#243A5E` | sidebar, primary buttons, headings on light |
| `--ink-deep` | `#1B2E4C` | active sidebar item background |
| `--ink-soft` | `#C8CFDC` | inactive sidebar labels |
| `--ink-muted` | `#9DAAC0` | sidebar subtitle |
| `--brass` | `#C8873B` | accent fills: timer border, active bar, progress |
| `--brass-text` | `#8A5418` | ochre as text or on a light fill (contrast-safe) |
| `--brass-wash` | `#F6EBDC` | ochre chip background |
| `--brass-wash-strong` | `#FDF6EC` | timer background |
| `--paper` | `#FBF9F4` | page background |
| `--surface` | `#FFFFFF` | cards, tables, inputs |
| `--surface-alt` | `#FDFCF9` | input fill, zebra row |
| `--line` | `#E6E1D7` | card and table borders |
| `--line-soft` | `#F1EEE7` | row separators, track backgrounds |
| `--line-input` | `#E0DBD0` | input borders |
| `--head` | `#F6F3EC` | table header row |
| `--pass` | `#2E7D5B` | marks 5–6, submitted, correct |
| `--pass-wash` | `#E8F2EC` | pass chip background |
| `--fail` | `#B3443A` | mark 2, overdue, unexcused, destructive |
| `--fail-wash` | `#F7E6E4` | fail chip background |
| `--text` | `#1C1F26` | body text |
| `--text-muted` | `#6E6A62` | secondary text, labels |

Ochre never carries text at `--brass`; it either fills a shape or is replaced by
`--brass-text` so contrast passes.

## Typography

- **Source Serif 4** — page headings, card titles, and mark numerals.
- **Inter** — everything else.

Both were chosen for full Cyrillic coverage. Mark numerals use the serif at weight 700;
timers add `font-variant-numeric: tabular-nums` so digits do not shift.

## Scale

Headings 34 / 25 / 21 / 19. Body 16, secondary 14, meta 13, labels 12 uppercase with
`letter-spacing: 0.05em`. Radius 9–10 on controls, 12–14 on cards, 999 on chips.
Cards are separated by borders, not shadows.

## Navigation

Desktop: fixed 248px left sidebar in `--ink`. The active item gets `--ink-deep` and a
3px `--brass` left bar. This replaces the flat row of links and holds 7–8 sections.

Mobile (< 768px): the sidebar becomes a bottom tab bar on `--surface` — four items, the
active one in `--ink` with a short brass underline. Students use phones, so their
navigation belongs under the thumb.

## Component rules

- A mark renders as a serif numeral on a tinted chip, coloured by band: >= 4.50 pass,
  >= 3.00 brass, below that fail. Never plain text in a cell.
- A card with a left `--brass` border means "due today". Everything else stays neutral.
- The exam timer is the only element with a 2px border, and it is ochre. Nothing else
  competes for that signal.
- Status chips: `--pass-wash` submitted / reviewed, `--brass-wash` awaiting review,
  `--line-soft` upcoming, `--fail-wash` overdue.
- Mark inputs are `type="number"` with `min=2 max=6 step=0.25`, matching the domain.
- Destructive buttons are solid `--fail`; secondary buttons are `--surface` with a
  `#C9CFDB` border and `--ink` text.
