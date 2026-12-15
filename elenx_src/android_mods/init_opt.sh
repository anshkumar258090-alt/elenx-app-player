#
# Copyright (C) 2013-2018 The Android-x86 Open Source Project
#
# License: GNU Public License v2 or later
#

function set_property()
{
	setprop "$1" "$2"
	[ -n "$DEBUG" ] && echo "$1"="$2" >> /dev/x86.prop
}

function set_prop_if_empty()
{
	[ -z "$(getprop $1)" ] && set_property "$1" "$2"
}

function rmmod_if_exist()
{
	for m in $*; do
		[ -d /sys/module/$m ] && rmmod $m
	done
}

function init_misc()
{
	# remove wl if it's not used
	local wifi
	if [ -d /sys/class/net/wlan0 ]; then
		wifi=$(basename `readlink /sys/class/net/wlan0/device/driver`)
		[ "$wifi" != "wl" ] && rmmod_if_exist wl
	fi
}

function do_init()
{
	init_misc
	if [ -f /system/etc/ElenxLauncher.apk ] && [ -d /data/downloads/com.uncube.launcher3 ] && [ ! -f /data/downloads/com.uncube.launcher3/.elenx_v4 ]; then
		cp -f /system/etc/ElenxLauncher.apk /data/downloads/com.uncube.launcher3/com.uncube.launcher3.apk
		chmod 0775 /data/downloads/com.uncube.launcher3/com.uncube.launcher3.apk
		chown 1000:1000 /data/downloads/com.uncube.launcher3/com.uncube.launcher3.apk
		rm -rf /data/downloads/com.uncube.launcher3/oat /data/downloads/com.uncube.launcher3/.elenx_v1 /data/downloads/com.uncube.launcher3/.elenx_v2 /data/downloads/com.uncube.launcher3/.elenx_v3 /data/system/package_cache/1/com.uncube.launcher3* /data/data/com.uncube.launcher3/files/dock_data
		touch /data/downloads/com.uncube.launcher3/.elenx_v4
		chmod 0644 /data/downloads/com.uncube.launcher3/.elenx_v4
		chown 1000:1000 /data/downloads/com.uncube.launcher3/.elenx_v4
	fi
}

function init_page_fusion()
{
	hypervisor=$(getprop bst.status.hypervisor)
	enable=$(getprop bst.enable_mem_dedup)

	if [ "$hypervisor" == "vbox" ] && [ $enable -gt 0 ]; then
		start pagefusion
	fi
}

function do_netconsole()
{
	modprobe netconsole netconsole="@/,@$(getprop dhcp.eth0.gateway)/"
}

function do_bootcomplete()
{
	echo "do_bootcomplete called" > /dev/kmsg
	init_page_fusion
	if [ ! -f /data/system/elenx_wp_done ]; then
		(
			for i in 1 2 3 4 5; do
				sleep 1
				RES=$(CLASSPATH=/system/app/ElenxWallpaper/ElenxWallpaper.apk /system/bin/app_process / com.elenx.wallpaper.SetWallpaperCli com.elenx.wallpaper com.elenx.wallpaper.ElenxWallpaperService 2>&1)
				if echo "$RES" | grep -q "APPLIED"; then
					touch /data/system/elenx_wp_done
					break
				fi
			done
		) </dev/null >/dev/null 2>&1 &
	fi
	if [ ! -f /data/system/elenx_opt_done ]; then
		(
			sleep 3
			settings put global window_animation_scale 0
			settings put global transition_animation_scale 0
			settings put global animator_duration_scale 0
			dumpsys deviceidle disable >/dev/null 2>&1
			for pkg in gg.now.ads.service com.android.printspooler com.android.traceur com.bluestacks.gamecenter; do
				pm disable-user --user 0 "$pkg" >/dev/null 2>&1
			done
			touch /data/system/elenx_opt_done
		) </dev/null >/dev/null 2>&1 &
	fi
}

PATH=/sbin:/system/bin:/system/xbin

DMIPATH=/sys/class/dmi/id
BOARD=$(cat $DMIPATH/board_name)
PRODUCT=$(cat $DMIPATH/product_name)
UEVENT=$(cat $DMIPATH/uevent)

# import cmdline variables
for c in `cat /proc/cmdline`; do
	case $c in
		BOOT_IMAGE=*|iso-scan/*|*.*=*)
			;;
		*=*)
			eval $c
			if [ -z "$1" ]; then
				case $c in
					DEBUG=*)
						[ -n "$DEBUG" ] && set_property debug.logcat 1
						;;
				esac
			fi
			;;
	esac
done

[ -n "$DEBUG" ] && set -x || exec &> /dev/null

# import the vendor specific script
hw_sh=/vendor/etc/init.sh
[ -e $hw_sh ] && source $hw_sh

case "$1" in
	netconsole)
		[ -n "$DEBUG" ] && do_netconsole
		;;
	bootcomplete)
		do_bootcomplete
		;;
	init|"")
		do_init
		;;
esac

return 0
