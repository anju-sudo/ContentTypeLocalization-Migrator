# Content Type Localization Migrator

Preview package for Umbraco 17.9 or later in the 17.x line. Install `Umbraco.ContentTypeLocalization.Migrator` and make its matching `ContentTypeLocalization.Migrator.Core` dependency available from the same feed. For local testing, add the workspace `artifacts` directory as a package source. This package does not install or run uSync.

1. Restart Umbraco and sign in as an administrator. Open Settings > Localization Migrator.
2. ZIP the matching uSync Dictionary and ContentTypes exports separately; upload both. Use Analyze files to get a preview.
3. Choose files, fields and UI cultures. Preserve regional cultures or set explicit overrides. Resolve missing translations or choose to skip unresolved references. Update the preview after every change.
4. Review the before/after references and issues, then download the ZIP. No site data is changed by the dashboard.
5. On staging, back up the database, localization assets and exports. Review the ZIP reports, deploy new assets (merge incremental assets manually), restart Umbraco, and review uSync differences before importing. Check editor labels in each affected backoffice language.
6. Keep your generated localization assets and migrated schema when removing the tool.

The CLI is a separate future deliverable. The package is for file-based migration only.

Maintained by Anju. See the [GitHub repository](https://github.com/anju-sudo/ContentTypeLocalization-Migrator) for source and [issues](https://github.com/anju-sudo/ContentTypeLocalization-Migrator/issues).
