# Contributing to WashingVR

Keep each change focused on one behavior. The [architecture guide](ARCHITECTURE.md) shows which code runs on both platforms.

## Before opening a pull request

- Add a reproducible test for changes to timing, input or chart parsing. Include boundary cases and malformed input where relevant.
- Run the [checks for the parts you changed](Docs/Testing.md). Say what you tested and what still needs a headset.
- For a tracking or performance issue, include the headset, runtime, refresh rate and steps to reproduce it. Give measurements for latency or frame rate claims.

## Code, art and music

Keep personal song libraries, recordings, credentials, signing keys and build outputs out of commits. Use small original charts for tests.

For a new dependency, record its source, revision and license in [third-party notices](THIRD_PARTY_NOTICES.md). Include required notices in each affected build. Get the maintainer’s approval before adding a dependency with copyleft, proprietary or unclear terms.

For new assets, record the creator, source, changes and permission to redistribute in [asset credits](ASSET_PROVENANCE.md). Don’t extract assets from other games or add unauthorized downloads.

## Rights concerns

The project has no formal trademark or patent clearance. Raise concerns about names, branding or interaction design before release.

Contact [the maintainer](https://github.com/aiexr) or open an issue with the affected path, revision, original work and requested correction. Keep personal information and confidential evidence out of public issues. Pause distribution of contested files until the concern is resolved.
