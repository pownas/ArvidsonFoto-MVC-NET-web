# Bootstrap 6 för agenter

Börja med [Bootstrap 6-skillen](SKILL.md) när en uppgift berör Bootstrap. Den pekar vidare till den relevanta migrations-, komponent- eller färgskillen och den lokala dokumentationen.

## Snabbnavigering

- [Migration från Bootstrap 5 till 6](bootstrap-v5-to-v6-migration/SKILL.md) – klassnamn, komponentmarkup, Sass och verifiering.
- [Bootstrap-komponenter](bootstrap-component/SKILL.md) – komponent-CSS, token maps och markup.
- [Färgsystem](bootstrap-color-system/SKILL.md) – teman, färglägen och färgtokens.
- [Dokumentationsindex](llms.md) – sökbara dokumentationssidor.
- [Fullständig dokumentation](llms-full.md) – fulltext; sök efter relevanta rubriker och API-namn i stället för att läsa hela filen.

## Projektets Bootstrap-installation

ArvidsonFoto använder en lokalt incheckad kopia av Bootstrap under `ArvidsonFoto/wwwroot/lib/bootstrap`; appen behöver varken NPM eller ett Bootstrap-NuGet-paket för att bygga eller köras. `wwwroot/lib/bootstrap/package.json` är metadata som följer med den kopierade Bootstrap-distributionen, inte en applikationsberoendereferens.

Ladda Bootstrap-CSS som en separat statisk fil med `asp-append-version` före `site.css`; importera den inte via CSS `@import`, eftersom importen annars saknar ASP.NET:s cache-busting-hash.

När Bootstrap 6-kunskap behövs:

1. Läs migrationsskillen vid uppgradering eller när layoutklasser inte verkar tillämpas.
2. Sök i `llms-full.md` efter dokumentationsrubriken eller klass/API-namnet som påverkas.
3. Kontrollera om den responsiva klassen använder viewport-breakpoint eller container query; prefixet ensamt avgör inte det.
4. Ändra projektets SCSS-källa och regenerera `site.css` samt dess source map enligt `compilerconfig.json`.
