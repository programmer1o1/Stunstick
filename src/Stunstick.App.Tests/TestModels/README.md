# Test models

`robot` and `crate` are made-up models that use many of the settings a QC file can have. `lever` has a collision model
whose parts share corners, and a first animation that turns and moves it. The files in `source` were
compiled with the StudioMDL that Stunstick bundles (`tools/studiomdl/bin/studiomdl -game <folder> -nop4 source/robot.qc`).
`QcSettingsTests` decompiles them and checks that every setting comes back.
