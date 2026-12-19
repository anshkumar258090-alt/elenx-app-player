package com.elenx.wallpaper;

import android.content.res.AssetFileDescriptor;
import android.media.MediaPlayer;
import android.service.wallpaper.WallpaperService;
import android.util.Log;
import android.view.Surface;
import android.view.SurfaceHolder;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

public class ElenxWallpaperService extends WallpaperService {
    private static final String TAG = "ElenxWallpaper";

    @Override
    public Engine onCreateEngine() {
        return new VideoEngine();
    }

    private class VideoEngine extends Engine {
        private MediaPlayer player;
        private boolean prepared = false;
        private boolean visible = false;
        private boolean surfaceReady = false;
        private int generation = 0;

        @Override
        public void onSurfaceCreated(SurfaceHolder holder) {
            super.onSurfaceCreated(holder);
            surfaceReady = true;
            startVideo(holder);
        }

        @Override
        public void onSurfaceChanged(SurfaceHolder holder, int format, int width, int height) {
            super.onSurfaceChanged(holder, format, width, height);
            if (player != null && prepared) {
                try {
                    Surface s = holder.getSurface();
                    if (s != null && s.isValid()) {
                        player.setSurface(s);
                    }
                } catch (Throwable t) {
                    Log.w(TAG, "onSurfaceChanged setSurface warning", t);
                }
            }
        }

        @Override
        public void onVisibilityChanged(boolean isVisible) {
            this.visible = isVisible;
            if (player == null) {
                if (isVisible && surfaceReady) {
                    startVideo(getSurfaceHolder());
                }
                return;
            }
            if (!prepared) {
                return;
            }
            try {
                if (isVisible) {
                    if (!player.isPlaying()) {
                        player.start();
                    }
                } else {
                    if (player.isPlaying()) {
                        player.pause();
                    }
                }
            } catch (Throwable t) {
                Log.w(TAG, "onVisibilityChanged warning", t);
            }
        }

        @Override
        public void onSurfaceDestroyed(SurfaceHolder holder) {
            surfaceReady = false;
            releasePlayer();
            super.onSurfaceDestroyed(holder);
        }

        @Override
        public void onDestroy() {
            surfaceReady = false;
            visible = false;
            releasePlayer();
            super.onDestroy();
        }

        private File ensureCachedVideo() throws Exception {
            File cacheFile = new File(getCacheDir(), "elenx_wp.mp4");
            if (cacheFile.exists() && cacheFile.length() > 1024 * 1024) {
                return cacheFile;
            }
            File tmp = new File(getCacheDir(), "elenx_wp.mp4.tmp");
            InputStream in = null;
            FileOutputStream out = null;
            try {
                in = getResources().openRawResource(R.raw.elenx_wp);
                out = new FileOutputStream(tmp);
                byte[] buf = new byte[65536];
                int n;
                while ((n = in.read(buf)) > 0) {
                    out.write(buf, 0, n);
                }
                out.flush();
            } finally {
                if (in != null) try { in.close(); } catch (Throwable ignored) {}
                if (out != null) try { out.close(); } catch (Throwable ignored) {}
            }
            if (cacheFile.exists()) {
                cacheFile.delete();
            }
            tmp.renameTo(cacheFile);
            return cacheFile;
        }

        private void startVideo(final SurfaceHolder holder) {
            releasePlayer();
            if (holder == null) return;
            final Surface surface = holder.getSurface();
            if (surface == null || !surface.isValid()) return;

            final int myGen = ++generation;
            try {
                final MediaPlayer mp = new MediaPlayer();
                player = mp;
                prepared = false;

                boolean loadedFd = false;
                try {
                    AssetFileDescriptor afd = getResources().openRawResourceFd(R.raw.elenx_wp);
                    if (afd != null) {
                        mp.setDataSource(afd.getFileDescriptor(), afd.getStartOffset(), afd.getLength());
                        afd.close();
                        loadedFd = true;
                    }
                } catch (Throwable fdErr) {
                    Log.w(TAG, "openRawResourceFd fallback to cache file", fdErr);
                }

                if (!loadedFd) {
                    File cached = ensureCachedVideo();
                    mp.setDataSource(cached.getAbsolutePath());
                }

                mp.setSurface(surface);
                try {
                    mp.setVideoScalingMode(MediaPlayer.VIDEO_SCALING_MODE_SCALE_TO_FIT_WITH_CROPPING);
                } catch (Throwable scaleErr) {
                    Log.w(TAG, "setVideoScalingMode warning", scaleErr);
                }

                mp.setOnPreparedListener(new MediaPlayer.OnPreparedListener() {
                    @Override
                    public void onPrepared(MediaPlayer m) {
                        if (myGen != generation || player != m || !surfaceReady) {
                            return;
                        }
                        prepared = true;
                        try {
                            m.setVolume(0f, 0f);
                            m.setLooping(true);
                            m.start();
                            Log.i(TAG, "MediaPlayer started, visible=" + visible);
                            if (!visible) {
                                m.pause();
                            }
                        } catch (Throwable t) {
                            Log.e(TAG, "Failed to start prepared MediaPlayer", t);
                        }
                    }
                });

                mp.setOnCompletionListener(new MediaPlayer.OnCompletionListener() {
                    @Override
                    public void onCompletion(MediaPlayer m) {
                        if (myGen != generation || player != m || !visible || !prepared) {
                            return;
                        }
                        try {
                            m.seekTo(0);
                            m.start();
                        } catch (Throwable ignored) {}
                    }
                });

                mp.setOnErrorListener(new MediaPlayer.OnErrorListener() {
                    @Override
                    public boolean onError(MediaPlayer m, int what, int extra) {
                        Log.e(TAG, "MediaPlayer error what=" + what + " extra=" + extra);
                        if (myGen == generation) {
                            prepared = false;
                        }
                        return true;
                    }
                });

                mp.prepareAsync();
            } catch (Throwable t) {
                Log.e(TAG, "startVideo failed", t);
                releasePlayer();
            }
        }

        private void releasePlayer() {
            generation++;
            prepared = false;
            MediaPlayer mp = player;
            player = null;
            if (mp != null) {
                try {
                    mp.setSurface(null);
                } catch (Throwable ignored) {}
                try {
                    if (mp.isPlaying()) mp.stop();
                } catch (Throwable ignored) {}
                try {
                    mp.release();
                } catch (Throwable ignored) {}
            }
        }
    }
}
