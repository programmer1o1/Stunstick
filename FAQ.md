# Stunstick FAQ

## How does Stunstick relate to Crowbar?

Stunstick is a cross-platform fork with a C#/.NET 10 CLI and an Avalonia desktop app. The original VB.NET WinForms application remains in `Crowbar.sln`. [Original Crowbar downloads and discussion](https://steamcommunity.com/groups/CrowbarTool)

## Does every Crowbar model work?

Use the [model format coverage table](parity.md#mdl-format-coverage) to check your version. In particular, the built-in preview has different format coverage from the decompiler. You can inspect a model’s version in the **Inspect** tab or with `stunstick inspect`.

## Why did a decompile produce a skeleton but no mesh?

For Source models, check that the matching `.vvd` and `.vtx` files are beside the MDL if the version stores them separately. Check **Write ref SMDs** in the desktop options and review the decompile log for missing files.

## Why did compilation produce an MDL but no PHY?

The QC must include a collision directive and reference a collision SMD. StudioMDL also needs a compatible physics backend. The bundled macOS build supplies one. For other compilers and platforms, see the [collision setup notes](tools/studiomdl/README.md#collision-models-on-linuxmacos).

## Why does the game not load models I compiled on a Mac?

The StudioMDL in Stunstick 0.2.1 and earlier for macOS wrote model files with a layout that games cannot read. Update Stunstick and compile the QC again.

## Why does StudioMDL say "Too many bones used in model"?

The bundled StudioMDL makes models for games that allow 128 bones. Some games, such as Portal 2, allow more. Set the StudioMDL of that game in **Games** or **Compile**.

## Which QC settings are lost when I decompile and compile a model?

Lines that start with `//` in the QC are settings that the bundled StudioMDL does not know. If the StudioMDL of your game does, remove the slashes. A few settings are not written at all. See the [parity notes](parity.md#qc-settings).

## How do I report a bug?

Include the platform, Stunstick version, model format or Steam App ID, steps or CLI command, and the relevant log. The desktop **Help** tab can copy or save the log. Attach a small sample you have permission to share if the problem depends on a particular asset. [Stunstick issue tracker](https://github.com/programmer1o1/Stunstick/issues)
