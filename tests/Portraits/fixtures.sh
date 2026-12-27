#!/bin/bash
# A calibration target with deliberately asymmetric margins. No real artwork.
set -euo pipefail
dir=${1:?provide an empty temporary directory}
mkdir "$dir"
function make_calibration_target {
    local name=$1 color=$2 width=$3 height=$4
    local x=91 y=35 lastX=$((90+width)) lastY=$((34+height))
    convert -size "$((width+129))x$((height+176))" xc:none \
        -fill "$color" -draw "rectangle $x,$y $lastX,$lastY" \
        -fill '#152039' -draw "rectangle 100,44 $((lastX-9)),$((lastY-9))" \
        -fill "$color" -draw "rectangle 110,54 $((lastX-19)),90 rectangle 110,$((lastY-35)) $((lastX-19)),$((lastY-19))" \
        -fill white -draw "circle $((x+width/2)),$((y+height/2)) $((x+width/2+16)),$((y+height/2))" \
        -strip "PNG32:$dir/$name.png"
}
make_calibration_target Nano '#E4B84E' 384 816
make_calibration_target Komori '#BBC8DF' 330 720
make_calibration_target 鈴宮鈴 '#D84941' 960 1920
make_calibration_target Aine '#B466BA' 880 680
make_calibration_target Oto '#D68A28' 310 703
make_calibration_target Oto.select '#DE9964' 510 890
make_calibration_target Oto.battle '#FFE666' 420 852
make_calibration_target Uru '#42B898' 291 715
make_calibration_target Shiori '#6677C9' 240 820
