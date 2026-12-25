package dev.allofus.fusioncore.setup;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.view.MotionEvent;
import android.view.View;
import android.widget.ScrollView;

/** A ScrollView with a scroll bar that can be dragged. Android's own only shows where you are. */
final class GrabScrollView extends ScrollView {
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final float density;
    private boolean held;
    private float grip;         // where on the bar the finger took it

    GrabScrollView(Context context) {
        super(context);
        density = context.getResources().getDisplayMetrics().density;
        setVerticalScrollBarEnabled(false);
    }

    private int most() {
        View child = getChildAt(0);
        return child == null ? 0 : Math.max(0, child.getHeight() - getHeight());
    }

    float barHeight() {
        return Math.min(getHeight(), Math.max(48 * density, (float) getHeight() * getHeight() / (getHeight() + most())));
    }

    // From the top of what's on screen
    float barTop() {
        return most() == 0 ? 0 : (getHeight() - barHeight()) * Math.min(1f, (float) getScrollY() / most());
    }

    // A finger needs more room than the bar is wide.
    private boolean onBar(MotionEvent e) {
        float around = 8 * density;
        return most() > 0 && e.getX() >= getWidth() - 32 * density && e.getY() >= barTop() - around && e.getY() <= barTop() + barHeight() + around;
    }

    @Override
    public boolean onInterceptTouchEvent(MotionEvent e) {
        if (e.getActionMasked() == MotionEvent.ACTION_DOWN && onBar(e)) return true;
        return super.onInterceptTouchEvent(e);
    }

    @Override
    public boolean onTouchEvent(MotionEvent e) {
        int action = e.getActionMasked();
        if (action == MotionEvent.ACTION_DOWN && onBar(e)) {
            super.onTouchEvent(e);      // a touch stops a page that's still rolling
            MotionEvent done = MotionEvent.obtain(e);
            done.setAction(MotionEvent.ACTION_CANCEL);
            super.onTouchEvent(done);
            done.recycle();
            held = true;
            grip = e.getY() - barTop();
            invalidate();
            return true;
        }
        if (!held) return super.onTouchEvent(e);
        if (action == MotionEvent.ACTION_MOVE) {
            float room = getHeight() - barHeight();
            if (room > 0) scrollTo(0, Math.round(Math.max(0, Math.min(1, (e.getY() - grip) / room)) * most()));
        } else if (action == MotionEvent.ACTION_UP || action == MotionEvent.ACTION_CANCEL) {
            held = false;
            invalidate();
        }
        return true;
    }

    @Override
    protected void dispatchDraw(Canvas canvas) {
        super.dispatchDraw(canvas);
        if (most() == 0) return;
        float wide = (held ? 10 : 7) * density, right = getWidth() - 3 * density, top = getScrollY() + barTop();
        paint.setColor(held ? 0xFFECEDEE : 0xFF9AA0A6);
        canvas.drawRoundRect(right - wide, top, right, top + barHeight(), wide / 2, wide / 2, paint);
    }
}
