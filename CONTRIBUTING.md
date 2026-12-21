# Contributing

Keep changes focused on one behavior. Put rules in the portable assemblies and hardware-specific behavior behind a small interface. Cover timing boundaries, invalid data and any new note types with deterministic tests. Run the portable suite from the root and use the Unity Test Runner for editor changes. Include headset model, runtime and measured results for claims about performance or latency.

## Source and asset review

- Design mechanics and presentation independently. Keep WashingVR as the only game identity. Do not use extracted software, recordings, artwork, models, charts or branding.
- Verify origin, revision, complete license and redistribution obligations before adding a dependency. Prefer MIT, BSD or Apache 2.0. Obtain explicit approval before proposing copyleft, proprietary or unclear terms. Preserve all notices in source and relevant builds.
- Record generated and imported content in [asset provenance](ASSET_PROVENANCE.md). Include the creator, process, source, rights, changes and any distribution restrictions.
- Keep user libraries, credentials, signing material, builds and machine-specific settings local. Never implement unlicensed downloads, protection bypasses or asset extraction.
- Review changes to the project name, interaction patterns, visual identity, import behavior and distribution with the maintainer. Raise potential copyright, trademark and patent issues before implementing a questionable feature. Independent development and a permissive source license do not establish clearance.

Before external distribution, review relevant jurisdictions and platform requirements, confirm the right to distribute every file, and document a contact and response process for rights complaints. No trademark or patent clearance has been obtained.

## Verification and reports

See [Testing](Docs/Testing.md) for the portable suite, Unity import checks and headset walkthrough. Use the [release checklist](Docs/Release.md) before publishing.

Report a rights concern through [the repository owner](https://github.com/aiexr) or a repository issue. Identify the affected path, revision, original work and requested correction. Keep confidential material and personal information out of public issues. Maintainers should pause distribution of contested material, check its provenance and document the resolution before restoring it.
