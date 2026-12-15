package com.elenx.wallpaper;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.LinearGradient;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RadialGradient;
import android.graphics.RectF;
import android.graphics.Shader;
import android.os.Handler;
import android.os.Looper;
import android.service.wallpaper.WallpaperService;
import android.view.SurfaceHolder;

public class ElenxWallpaperService extends WallpaperService {
    @Override
    public Engine onCreateEngine() {
        return new ElenxEngine();
    }

    private class ElenxEngine extends Engine {
        private final Handler handler = new Handler(Looper.getMainLooper());
        private boolean visible = false;
        private int width = 0;
        private int height = 0;
        private long startTimeNs = System.nanoTime();
        private float xOffset = 0.5f;

        private final Paint bgPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint bitmapPaint = new Paint(Paint.ANTI_ALIAS_FLAG | Paint.FILTER_BITMAP_FLAG);
        private final Paint wavePaint1 = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint wavePaint2 = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint wavePaint3 = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint strokePaint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint gridPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path wavePath = new Path();
        private final RectF tmpRect = new RectF();

        private Bitmap glowSprite;
        private Bitmap orbSprite;

        private final float[] orbX = {0.14f, 0.29f, 0.45f, 0.62f, 0.77f, 0.89f, 0.22f, 0.53f};
        private final float[] orbY = {0.22f, 0.68f, 0.35f, 0.76f, 0.26f, 0.59f, 0.82f, 0.49f};
        private final float[] orbR = {0.020f, 0.026f, 0.015f, 0.029f, 0.021f, 0.017f, 0.024f, 0.027f};
        private final float[] orbSpd = {0.40f, -0.34f, 0.54f, -0.28f, 0.46f, -0.50f, 0.32f, -0.42f};

        private final Runnable drawRunner = new Runnable() {
            @Override
            public void run() {
                drawFrame();
                if (visible) {
                    handler.postDelayed(this, 50); // Smooth ~20fps ambient motion with ultra-low CPU/GPU load
                }
            }
        };

        ElenxEngine() {
            wavePaint1.setStyle(Paint.Style.FILL);
            wavePaint2.setStyle(Paint.Style.FILL);
            wavePaint3.setStyle(Paint.Style.FILL);

            strokePaint.setStyle(Paint.Style.STROKE);
            strokePaint.setStrokeWidth(2.0f);
            strokePaint.setColor(0x55FFFFFF);

            gridPaint.setStyle(Paint.Style.STROKE);
            gridPaint.setStrokeWidth(1.0f);
            gridPaint.setColor(0x1464748B);
        }

        private Bitmap createRadialSprite(int size, int centerColor, int edgeColor) {
            Bitmap bmp = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888);
            Canvas bc = new Canvas(bmp);
            Paint p = new Paint(Paint.ANTI_ALIAS_FLAG);
            float half = size * 0.5f;
            p.setShader(new RadialGradient(half, half, half, centerColor, edgeColor, Shader.TileMode.CLAMP));
            bc.drawCircle(half, half, half, p);
            return bmp;
        }

        @Override
        public void onSurfaceChanged(SurfaceHolder holder, int format, int width, int height) {
            super.onSurfaceChanged(holder, format, width, height);
            this.width = width;
            this.height = height;
            rebuildShaders();
            drawFrame();
        }

        private void rebuildShaders() {
            if (width <= 0 || height <= 0) return;
            bgPaint.setShader(new LinearGradient(
                    0, 0, width, height,
                    new int[]{0xFFAAB3C0, 0xFFB8C0CC, 0xFF939EAE, 0xFF6E7A8D},
                    new float[]{0f, 0.35f, 0.72f, 1f},
                    Shader.TileMode.CLAMP));

            wavePaint1.setShader(new LinearGradient(
                    0, height * 0.35f, width, height,
                    0x44E2E8F0, 0x667C889A, Shader.TileMode.CLAMP));

            wavePaint2.setShader(new LinearGradient(
                    0, height * 0.45f, width, height,
                    0x55CBD5E1, 0x665B6779, Shader.TileMode.CLAMP));

            wavePaint3.setShader(new LinearGradient(
                    0, height * 0.60f, width, height,
                    0x44BAC3D0, 0x99424E60, Shader.TileMode.CLAMP));

            if (glowSprite == null) {
                glowSprite = createRadialSprite(256, 0x38FFFFFF, 0x00FFFFFF);
            }
            if (orbSprite == null) {
                orbSprite = createRadialSprite(96, 0x77FFFFFF, 0x007C889A);
            }
        }

        @Override
        public void onVisibilityChanged(boolean visible) {
            this.visible = visible;
            handler.removeCallbacks(drawRunner);
            if (visible) {
                handler.post(drawRunner);
            }
        }

        @Override
        public void onOffsetsChanged(float xOffset, float yOffset, float xOffsetStep, float yOffsetStep, int xPixelOffset, int yPixelOffset) {
            this.xOffset = xOffset;
        }

        @Override
        public void onDestroy() {
            visible = false;
            handler.removeCallbacks(drawRunner);
            if (glowSprite != null) { glowSprite.recycle(); glowSprite = null; }
            if (orbSprite != null) { orbSprite.recycle(); orbSprite = null; }
            super.onDestroy();
        }

        private void drawWave(Canvas c, float t, float baseYFrac, float ampFrac, float freq, float phase, Paint fill, boolean drawHighlight) {
            float w = width;
            float h = height;
            float baseY = h * baseYFrac;
            float amp = h * ampFrac;
            float parallax = (xOffset - 0.5f) * 80f;

            wavePath.reset();
            wavePath.moveTo(0, h);
            int steps = 28;
            for (int i = 0; i <= steps; i++) {
                float u = (float) i / steps;
                float x = u * w;
                float y = baseY
                        + (float) Math.sin(u * freq * Math.PI * 2.0 + t + phase + parallax * 0.005f) * amp
                        + (float) Math.cos(u * (freq * 0.65f) * Math.PI * 2.0 - t * 0.7f + phase) * (amp * 0.45f);
                wavePath.lineTo(x, y);
            }
            wavePath.lineTo(w, h);
            wavePath.close();
            c.drawPath(wavePath, fill);

            if (drawHighlight) {
                wavePath.reset();
                for (int i = 0; i <= steps; i++) {
                    float u = (float) i / steps;
                    float x = u * w;
                    float y = baseY
                            + (float) Math.sin(u * freq * Math.PI * 2.0 + t + phase + parallax * 0.005f) * amp
                            + (float) Math.cos(u * (freq * 0.65f) * Math.PI * 2.0 - t * 0.7f + phase) * (amp * 0.45f);
                    if (i == 0) wavePath.moveTo(x, y);
                    else wavePath.lineTo(x, y);
                }
                c.drawPath(wavePath, strokePaint);
            }
        }

        private void drawFrame() {
            if (width <= 0 || height <= 0) return;
            SurfaceHolder holder = getSurfaceHolder();
            Canvas c = null;
            try {
                c = holder.lockCanvas();
                if (c == null) return;

                float t = (System.nanoTime() - startTimeNs) / 1_000_000_000.0f;

                c.drawRect(0, 0, width, height, bgPaint);

                if (glowSprite != null) {
                    float gx = width * (0.5f + 0.25f * (float) Math.sin(t * 0.28f));
                    float gy = height * (0.32f + 0.12f * (float) Math.cos(t * 0.21f));
                    float gr = Math.max(width, height) * 0.55f;
                    tmpRect.set(gx - gr, gy - gr, gx + gr, gy + gr);
                    c.drawBitmap(glowSprite, null, tmpRect, bitmapPaint);
                }

                float shift = (t * 28f) % 140f;
                for (float x = -height + shift; x < width + height; x += 140f) {
                    c.drawLine(x, 0, x + height * 0.35f, height, gridPaint);
                }

                if (orbSprite != null) {
                    float minDim = Math.min(width, height);
                    for (int i = 0; i < orbX.length; i++) {
                        float ox = ((orbX[i] + t * orbSpd[i] * 0.04f + (float) Math.sin(t * 0.45f + i) * 0.025f) % 1.15f);
                        if (ox < -0.08f) ox += 1.2f;
                        float oy = ((orbY[i] + (float) Math.cos(t * 0.38f + i * 1.3f) * 0.045f) % 1.1f);
                        if (oy < -0.05f) oy += 1.15f;
                        float cx = ox * width;
                        float cy = oy * height;
                        float r = orbR[i] * minDim * (0.9f + 0.15f * (float) Math.sin(t * 1.1f + i));
                        tmpRect.set(cx - r, cy - r, cx + r, cy + r);
                        c.drawBitmap(orbSprite, null, tmpRect, bitmapPaint);
                    }
                }

                drawWave(c, t * 0.65f, 0.56f, 0.055f, 1.3f, 0.0f, wavePaint1, true);
                drawWave(c, -t * 0.50f, 0.68f, 0.048f, 1.7f, 2.1f, wavePaint2, true);
                drawWave(c, t * 0.85f, 0.80f, 0.040f, 2.1f, 4.2f, wavePaint3, false);

            } finally {
                if (c != null) {
                    try {
                        holder.unlockCanvasAndPost(c);
                    } catch (Exception ignored) {}
                }
            }
        }
    }
}
