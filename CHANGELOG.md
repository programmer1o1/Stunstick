# Changelog

## 0.3.0

### Easier to install

- You no longer need to install .NET. Each download contains what it needs.
- On macOS, Stunstick is now a normal app with its own icon.
- On Linux, the programs in the ZIP are ready to run.

### Models

- **Games could not load models that were compiled with the StudioMDL in the macOS packages.** This is fixed. If you compiled models on a Mac with an older version, compile them again.
- Decompiling now keeps attachments, hitboxes, surface properties, contents, activities, animation events, IK rules, pose parameters, layers, key values, break pieces, included models and more. Before, these were left out without a warning.
- Objects whose collision model was compiled on macOS now turn, slide and come to rest in games as they do with Valve's StudioMDL. Before, they kept bouncing and sliding.
- A thin part no longer turns the whole collision model into one block, and `$concaveperjoint` works in the StudioMDL for macOS.
- Decompiling puts the collision model where the model is. For many moving objects, mostly from newer games, it was turned or moved. The preview had the same problem.
- Parts of a collision model that touch each other stay separate when you compile it again.
- Models with more than one skin can be compiled again after decompiling.
- Eyes that share a texture, and some rules for facial expressions, are no longer lost.
- StudioMDL explains that a model has too many bones, or an animation too many frames, instead of crashing.

### Fixed

- On macOS, Stunstick used about 40% of a processor core while doing nothing.
- On macOS, opening a file while Stunstick was already running did nothing.
- The StudioMDL in the macOS packages is now built for macOS 12 and newer. Before, it was built only for the macOS version of the computer that made the release.
- Results and errors now appear at the bottom of the window, not only in the collapsed log. Errors name the file they are about.
- A failed publish no longer leaves a copy of the addon in the temporary folder.
- Many fixes for damaged, unusual and very large VPK, FPX, GMA, APK and HFS files. A failed or canceled job no longer leaves a broken file behind.
- A file larger than the split size of a VPK no longer stops packing. It gets an archive of its own.
- Packages can no longer write files outside the folder you extract them to.

### Garry's Mod addons

- Choose the addon type in the Pack tab or with `--gma-type`. The Workshop tab now also offers `entity`.
- Packing warns about empty files and tags that the official packer refuses.
- Finder and Explorer files such as `.DS_Store` are left out of packages.

### Command line

- `stunstick <command> --help` shows only that command.
- Misspelled options give a warning instead of being ignored.
- Ctrl+C stops cleanly.
- `--version` shows the real version, and `--help` no longer reports an error to scripts.

### For developers

- Stunstick now uses .NET 10, because .NET 8 is out of support.
- Updated Tmds.DBus.Protocol, which had a known vulnerability on Linux.

## 0.2.1 and earlier

See the [GitHub releases](https://github.com/programmer1o1/Stunstick/releases).
