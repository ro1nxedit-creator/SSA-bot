# Third-party notices

## OasisBot

- Project: OasisBot, maintained by the Silkroad Developer Community.
- Source: <https://github.com/Silkroad-Developer-Community/OasisBot>
- License: GNU Affero General Public License, version 3 (AGPL-3.0).
- Integration: Oasis Control starts OasisBot as a separate process and passes profile/account/character command-line options.
- Source modification: `patches/oasisbot-cli-account.patch` makes the existing `--account` option select the matching saved login during automatic login and lets `--character` work independently. The build script includes that patch and the corresponding source tree in `OasisBot-Source.zip` inside the extracted runtime.

The build script fetches and builds upstream source (including submodules) and includes the upstream `LICENSE` file, third-party notice, and matching source with the generated executable. Review the upstream license and source before distributing binaries built from it.
