# Content Type Localization Migrator

Migrate legacy dictionary-based content type labels from Umbraco 13 to native backoffice localization on Umbraco 17. Preview changes and generate localization assets and updated uSync exports without modifying the running site.

## Requirements

- Target site: Umbraco 17.9 or later in the 17.x line, running on .NET 10.
- Two uSync exports: a Dictionary folder and a ContentTypes folder, each zipped separately. Use exports suitable for your target uSync version; this tool does not convert uSync schemas.
- An administrator account on the target site's backoffice.

## Install and migrate

This is a preview. Install `Umbraco.ContentTypeLocalization.Migrator` from a feed that also contains the matching `ContentTypeLocalization.Migrator.Core` package. When testing locally, add the folder containing both `.nupkg` files as a package source. The migrator does not install or run uSync.

1. Rebuild and restart the Umbraco site. Sign in as an administrator and open the **Localization Migrator** dashboard on the main **Settings** page, not the uSync workspace.
2. Upload the Dictionary and ContentTypes ZIPs. Analyze the files, select fields and languages, and review the proposed changes and any missing translations or fallbacks.
3. Download the ZIP. It contains the localization manifest and language modules, the revised ContentTypes files, and migration reports. Original exports are not modified.
4. On staging, back up your database and files. Deploy the generated localization files to the site's `App_Plugins` location and restart Umbraco. If the ZIP contains `MergeOnly`, merge the new entries instead of overwriting your existing localization files.
5. Review the uSync differences and manually import only the intended changes. Verify the backoffice labels in each affected UI culture. Keep the generated localization assets if you remove the migrator.

## Build the packages

From the repository root, run:

```sh
dotnet pack src/Migrator.Core -c Release -o artifacts
dotnet pack src/Migrator.Umbraco -c Release -o artifacts
```

The repository contains the package source and synthetic test fixtures. The development site's database, settings, and uSync exports are not included.

## Run the tests

```sh
dotnet test tests/Migrator.Tests -c Release
node --test tests/Migrator.Tests/dashboard.test.mjs
```

Maintained by **Anju**. Report problems in [GitHub Issues](https://github.com/anju-sudo/ContentTypeLocalization-Migrator/issues).
