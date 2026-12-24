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

function apply_runtime_perf_tunables()
{
	set_property logd.logpersistd.enable false
	set_property persist.debug.atrace.boottrace 0
	set_property persist.traced.enable 0
	set_property dalvik.vm.dex2oat-minidebuginfo false
	set_property dalvik.vm.dex2oat-threads 4
	set_property dalvik.vm.boot-dex2oat-threads 4
	set_property profiler.force_disable_err_rpt 1
	set_property profiler.force_disable_ulog 1

	[ -w /proc/sys/vm/swappiness ] && echo 10 > /proc/sys/vm/swappiness
	[ -w /proc/sys/vm/vfs_cache_pressure ] && echo 50 > /proc/sys/vm/vfs_cache_pressure
	[ -w /proc/sys/vm/dirty_ratio ] && echo 40 > /proc/sys/vm/dirty_ratio
	[ -w /proc/sys/vm/dirty_background_ratio ] && echo 10 > /proc/sys/vm/dirty_background_ratio
	[ -w /sys/block/sda/queue/read_ahead_kb ] && echo 512 > /sys/block/sda/queue/read_ahead_kb
	[ -w /sys/block/sdb/queue/read_ahead_kb ] && echo 512 > /sys/block/sdb/queue/read_ahead_kb
	[ -w /proc/sys/net/core/rmem_max ] && echo 1048576 > /proc/sys/net/core/rmem_max
	[ -w /proc/sys/net/core/wmem_max ] && echo 1048576 > /proc/sys/net/core/wmem_max
}

function do_init()
{
	init_misc
	apply_runtime_perf_tunables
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
	apply_runtime_perf_tunables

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

	if [ ! -f /data/system/elenx_opt_done_v3 ]; then
		(
			# Wait until Android finishes booting so first-boot UI & launcher never contend with settings/pm
			w=0
			while [ "$(getprop sys.boot_completed)" != "1" ] && [ $w -lt 30 ]; do
				sleep 1
				w=$((w + 1))
			done
			sleep 4

			settings put global window_animation_scale 0
			settings put global transition_animation_scale 0
			settings put global animator_duration_scale 0
			settings put global package_verifier_enable 0
			settings put global verifier_verify_adb_installs 0
			settings put global heads_up_notifications_enabled 0
			settings put global wifi_networks_available_notification_on 0
			settings put global wifi_scan_always_enabled 0
			settings put global ble_scan_always_enabled 0
			settings put global bluetooth_on 0
			settings put global app_standby_enabled 0
			settings put global adaptive_battery_management_enabled 0
			settings put system sound_effects_enabled 0
			settings put system haptic_feedback_enabled 0
			settings put system lockscreen_sounds_enabled 0
			settings put system dtmf_tone 0
			settings put system power_sounds_enabled 0
			settings put system notification_light_pulse 0
			settings put secure screensaver_enabled 0
			dumpsys deviceidle disable >/dev/null 2>&1

			# Ensure essential BlueStacks / Play Games / Media / Storage packages stay enabled
			for rpkg in \
				com.bluestacks.home \
				com.bluestacks.gamecenter \
				com.bluestacks.billing.service \
				com.android.gallery3d \
				com.android.camera2 \
				com.google.android.play.games \
				com.google.android.backuptransport \
				com.google.android.feedback \
				com.android.storagemanager
			do
				pm enable "$rpkg" >/dev/null 2>&1
			done

			# Disable only pure ads/bloat & unused PIM services (never install/import/PlayGames deps)
			for pkg in \
				gg.now.ads.service \
				gg.now.accounts \
				gg.now.billing.interceptor \
				gg.now.billing.service2 \
				gg.now.billing.service \
				com.bluestacks.bsxlauncher \
				com.bluestacks.nowgg \
				com.bluestacks.piggy \
				com.bluestacks.quest \
				com.android.printspooler \
				com.android.traceur \
				com.android.bookmarkprovider \
				com.android.providers.calendar \
				com.google.android.syncadapters.calendar \
				com.android.contacts \
				com.google.android.syncadapters.contacts \
				com.android.providers.userdictionary
			do
				pm disable-user --user 0 "$pkg" >/dev/null 2>&1
			done

			touch /data/system/elenx_opt_done /data/system/elenx_opt_done_v2 /data/system/elenx_opt_done_v3
		) </dev/null >/dev/null 2>&1 &
	fi

	# Boost Free Fire / Free Fire MAX / Free Fire India + clean stale logs on every boot
	(
		sleep 10
		for ff in com.dts.freefireth com.dts.freefiremax com.garena.game.ffi; do
			if pm path "$ff" >/dev/null 2>&1; then
				dumpsys deviceidle whitelist +"$ff" >/dev/null 2>&1
				cmd appops set "$ff" RUN_IN_BACKGROUND allow >/dev/null 2>&1
				cmd appops set "$ff" RUN_ANY_IN_BACKGROUND allow >/dev/null 2>&1
			fi
		done
		rm -f /data/misc/logd/logcat* /data/anr/* /data/tombstones/* 2>/dev/null
	) </dev/null >/dev/null 2>&1 &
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
