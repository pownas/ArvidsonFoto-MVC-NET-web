---
name: bootstrap
description: Use the repository's Bootstrap 6 documentation and skills for Bootstrap migrations, styling, layout, components, and color systems.
---

# Bootstrap 6 in this repository

Use this entrypoint before editing Bootstrap markup or styles. The repository vendors Bootstrap locally, so verify behavior against the checked-in Bootstrap version and skills rather than assuming Bootstrap 5 conventions.

## Route to the right reference

- Upgrading or debugging Bootstrap 5-to-6 markup/classes: [migration skill](bootstrap-v5-to-v6-migration/SKILL.md).
- Building or adjusting component CSS: [component skill](bootstrap-component/SKILL.md).
- Themes, semantic colors, or color modes: [color-system skill](bootstrap-color-system/SKILL.md).
- Browse available pages in [llms.md](llms.md), then search [llms-full.md](llms-full.md) for the relevant heading or identifier.

## ArvidsonFoto rules

- Bootstrap is vendored under `ArvidsonFoto/wwwroot/lib/bootstrap`; the app has no NPM or Bootstrap-NuGet dependency. Its `package.json` is vendor metadata, not an app manifest.
- Check the vendored version in `ArvidsonFoto/wwwroot/lib/bootstrap/package.json`.
- Bootstrap is linked as a static stylesheet with `asp-append-version` in `ArvidsonFoto/Views/Shared/_Layout.cshtml`, before `site.css`; do not move it to an unversioned CSS `@import`.
- Edit `ArvidsonFoto/wwwroot/css/site.scss`, not generated CSS. Regenerate `site.css` and `site.css.map` using `ArvidsonFoto/compilerconfig.json` after SCSS changes.
- Bootstrap 6 responsive classes use prefix-colon syntax (for example `lg:col-2`). Confirm the relevant skill/docs for component renames and whether a responsive prefix uses viewport or container queries.