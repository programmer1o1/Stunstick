$modelname "test/robot.mdl"
$body "body" "robot.smd"
$cdmaterials "models/test/"
$texturegroup "skinfamilies"
{
	{ "red" }
	{ "blue" }
}
$surfaceprop "metal"
$jointsurfaceprop "arm" "rubber"
$contents "monster" "solid"
$jointcontents "hand" "grate"
$illumposition 1 2 30
$eyeposition 3 4 40
$mostlyopaque
$bonemerge "hand"
$controller 0 "arm" ZR -30 30
$attachment "grip" "hand" 1 2 3 rotate 10 20 30
$attachment "eyes" "root" 0 0 12 rotate 0 90 0
$cbox -1 -2 -3 4 5 6
$bbox -10 -11 0 12 13 50
$hboxset "default"
$hbox 1 "root" -4 -4 1 4 4 9
$hbox 5 "arm" -2 -2 -2 2 2 6
$keyvalues
{
	prop_data
	{
		"base" "Metal.Small"
		"health" "25"
	}
}
$poseparameter "aim" -45 45 loop 360
$ikchain "arm_ik" "hand" knee 0 1 0
$sequence "idle" "robot.smd" fps 1 loop activity "ACT_IDLE" 1
$sequence "wave" "robot_wave.smd" fps 20 activity "ACT_WAVE" 3 snap fadein 0.4 fadeout 0.1 {
	{ event AE_TEST 4 "left foot" }
	{ event 1004 10 "sound" }
	ikrule "arm_ik" touch "root" range 2 4 6 8
	node "standing"
	addlayer "idle"
	keyvalues { "speed" "2" }
}
$includemodel "test/shared.mdl"
$collisionjoints "robot_physics.smd" {
	$mass 40
	$animatedfriction 1 100 0.5 0.3 0
	$jointconstrain "arm" x limit -10 10 0
}
$collisiontext { break { "model" "test/piece.mdl" "health" "5" } }
