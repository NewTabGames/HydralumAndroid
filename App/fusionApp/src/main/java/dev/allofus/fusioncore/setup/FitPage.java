package dev.allofus.fusioncore.setup;

import android.content.Context;
import android.view.View;
import android.view.ViewGroup;

import java.util.ArrayList;
import java.util.List;

/** A list that always fits: when there isn't enough room it gets a little smaller, or uses two columns, instead of scrolling. */
final class FitPage extends ViewGroup {
    private static final float SMALLEST = 0.3f, STILL_EASY = 0.75f;
    private static final int GAP = 8, NARROWEST = 220;      // dp

    private final List<View> cards = new ArrayList<>(), buttons = new ArrayList<>();
    private final float density;
    private int columns = 1;
    private float scale = 1f;

    FitPage(Context context) {
        super(context);
        density = getResources().getDisplayMetrics().density;
    }

    void clear() {
        removeAllViews();
        cards.clear();
        buttons.clear();
    }

    void card(View view) {
        cards.add(view);
        addView(view);
    }

    void button(View view) {
        buttons.add(view);
        addView(view);
    }

    float scale() {
        return scale;
    }

    @Override
    protected void onMeasure(int widthSpec, int heightSpec) {
        int width = MeasureSpec.getSize(widthSpec), height = MeasureSpec.getSize(heightSpec);
        if (MeasureSpec.getMode(heightSpec) == MeasureSpec.UNSPECIFIED) height = Integer.MAX_VALUE;
        columns = 1;
        scale = biggest(width, height, 1);
        if (scale < STILL_EASY) {
            float two = biggest(width, height, 2);
            if (two > scale) {
                scale = two;
                columns = 2;
            }
        }
        int used = arrange(width, columns, scale, true);
        setMeasuredDimension(width, height == Integer.MAX_VALUE ? used : height);
    }

    private float biggest(int width, int height, int columns) {
        for (float at = 1f; at > SMALLEST; at -= 0.02f) {
            if (columns > 1 && width / at / columns < NARROWEST * density) continue;
            if (arrange(width, columns, at, false) <= height) return at;
        }
        return columns > 1 ? 0f : SMALLEST;
    }

    @Override
    protected void onLayout(boolean changed, int left, int top, int right, int bottom) {
        arrange(right - left, columns, scale, true);
    }

    /** Measures everything at this size, puts it in its place if `place`, and returns the height it takes. */
    private int arrange(int width, int columns, float scale, boolean place) {
        float gap = GAP * density, y = 0;
        int full = (int) (width / scale);
        for (List<View> group : List.of(cards, buttons)) {
            for (int i = 0; i < group.size(); i += columns) {
                int here = Math.min(columns, group.size() - i);        // the odd one out gets the whole row
                int wide = (int) ((full - gap * (here - 1)) / here), tall = 0;
                for (int j = 0; j < here; j++) {
                    View view = group.get(i + j);
                    view.measure(exactly(wide), MeasureSpec.makeMeasureSpec(0, MeasureSpec.UNSPECIFIED));
                    tall = Math.max(tall, view.getMeasuredHeight());
                }
                for (int j = 0; j < here && place; j++) {
                    View view = group.get(i + j);
                    view.measure(exactly(wide), exactly(tall));
                    int x = Math.round(j * (wide + gap) * scale), top = Math.round(y * scale);
                    view.setPivotX(0);
                    view.setPivotY(0);
                    view.setScaleX(scale);
                    view.setScaleY(scale);
                    view.layout(x, top, x + wide, top + tall);
                }
                y += tall + gap;
            }
        }
        return (int) Math.ceil(Math.max(0, y - gap) * scale);
    }

    private static int exactly(int size) {
        return MeasureSpec.makeMeasureSpec(size, MeasureSpec.EXACTLY);
    }
}
