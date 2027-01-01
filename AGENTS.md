# AGENTS.md

Bilingual (es/en) site for Cortelazor built as an ASP.NET Core MVC app (.NET 10) and prerendered to static HTML with AspNetStatic. No database or API; all content is local files read at runtime.

Production site: https://www.vivecortelazor.es/ (targeted by `tests/ViveCortelazor.Tests/production.runsettings` and the hardcoded `RedirectionInProduction` tests).

## Layout

- `src/ViveCortelazor/` — ASP.NET Core app, Razor views, services, `Content/`, `wwwroot/`, `.resx` view translations in `Resources/Views/`.
- `tests/ViveCortelazor.Tests/` — NUnit + Playwright browser tests against a *running/generated* site.
- `scripts/CreateBlogPost.ps1` — interactive helper that scaffolds blog content + image folders.
- `.github/workflows/ci.yml` — branch CI; `azure-static-web-apps-*.yml` — deploy on `master`; `test-production.yml` — manual production checks.

## Commands

Run dev site (from `src/ViveCortelazor`, serves `http://localhost:5033`, e.g. `/es`, `/en`):

```powershell
dotnet run --launch-profile http
```

Generate static site the way CI does (creates `../../web`; output dirs are not gitignored, don't commit them):

```powershell
cd src/ViveCortelazor
dotnet run --launch-profile ContinuousIntegration --no-restore --configuration Release ssg ../../web
```

Deploy workflow instead uses `--launch-profile Production ... ssg ../../dist`.

Tests (from `tests/ViveCortelazor.Tests`):

```powershell
dotnet restore
dotnet build
pwsh bin/Debug/net10.0/playwright.ps1 install   # first time only
dotnet test --settings local.runsettings         # expects site at http://localhost:5033/
```

- `ci.runsettings` expects `http://localhost:8080/` (serve generated `web/` there); `production.runsettings` targets the live site.
- Run a subset with standard NUnit filtering, e.g. `dotnet test --settings local.runsettings --filter "FullyQualifiedName~HasTitle"`.
- `RedirectionInProduction` hits hardcoded production URLs; filter it out for offline/local checks.

There is no lint/typecheck/format config; build + tests are the checks.

## Content and routing

- Routes are **generated at startup** in `Extensions/ControllerRouteExtensions.cs` by scanning `Content/Pages` and `Content/Blog`. Adding/removing/renaming content requires restarting/rebuilding; no manual route table.
- URL slugs come from `Slug` in `data.<lang>.json`, not from folder names. A folder must contain `data.es.json`, `data.en.json`, `text.es.md`, `text.en.md`; missing files surface as `ContentViewModel.ContentError`.
- Blog folders are named `yyyy-MM-dd-slug`; the first 10 chars are parsed as the post date. Posts are ordered by date; listing pages show 10 per page, home shows latest 3.
- Folder names must match across `es`/`en`; language switching and tests match content by folder name, so keep the same folder and pair localized slugs (`es` ↔ `en`). Special hardcoded route pairs live in `ControllerRouteExtensions.cs` (e.g. `es/privacidad` ↔ `en/privacy`, `es/donde-dormir` ↔ `en/where-to-sleep`).
- UI strings are localized via suffix-based `.resx` resources (`Resources/Views/...`) and `lang` route value (`es` default, `en`).
- Add content with `scripts/CreateBlogPost.ps1` or copy an existing folder. Images referenced from markdown/JSON live under `wwwroot/images/...`.

## SEO, indexing and monitoring

Automated SEO coverage in the test suite:

- `SiteCrawlTests`: titles, descriptions, canonical/hreflang/x-default tags, robots meta, structured data, single H1 and sequential heading levels, image/link HTTP checks, and absence of blog links in header/footer.
- `IndexingTests`: `robots.txt` points to `sitemap.xml`; sitemap contains every expected page/post/pagination URL once and excludes root, privacy and cookie pages.
- `RedirectionInProduction`: production root redirects for users and bots plus canonical/hreflang tags for bots.

Manual checks after deploying to production:

- Confirm the `Deploy` workflow is green and run `dotnet test --settings production.runsettings` (or a subset) against `https://www.vivecortelazor.es/`.
- Google Search Console: submit `https://www.vivecortelazor.es/sitemap.xml`, review page indexing/coverage, hreflang/canonical issues and Core Web Vitals.
- Bing Webmaster Tools: submit the same sitemap and check crawl/indexing errors.
- Spot-check production `robots.txt`, `sitemap.xml`, a non-existent URL (404 + `noindex,follow`) and redirect headers.
- Run PageSpeed Insights/Lighthouse on mobile and desktop when changing images, CSS, JS or third-party scripts.

## Tests and gotchas

- Test cases are generated dynamically from `Content/` at test time (via `ContentService`): only the latest 10 blog posts per language are covered, all pages are covered.
- Tests verify titles, canonical/hreflang meta tags, language switch UI, and that every `<img>`, CSS/JS asset, meta image, and link on tested pages resolves with HTTP 200. External link checks go to the real internet; known bot-blocked domains are allowlisted with expected status codes in `ViveCortelazorTests.LinksHttpErrors`.
- The static generator emits `/404.html` and `sitemap.xml`; sitemap URLs use `WebSettings:Host` from the active `appsettings.<Environment>.json` (`localhost:8080` for ContinuousIntegration, production host for Production). Keep it aligned with the server port used by tests.
- Content `.md` files are copied to build output by custom MSBuild targets (`CleanContentDirectories`) in both csproj files; tests resolve `Content/...` relative to their output directory.
