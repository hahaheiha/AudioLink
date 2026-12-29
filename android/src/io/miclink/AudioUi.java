package io.miclink;

import android.content.Context;
import android.graphics.*;
import android.graphics.drawable.*;
import android.os.SystemClock;
import android.util.TypedValue;
import android.view.*;
import android.widget.*;
import java.util.function.IntConsumer;

final class AudioUi {
    static final int INK=0xff14243a,GRAY=0xff56667d,BLUE=0xff215ae1,GREEN=0xff54e6bc,
            LIGHT=0xffe9f0ff,BG=0xfff4f7fc,WHITE=Color.WHITE;
    private final Context context;

    AudioUi(Context context) { this.context=context; }
    int dp(int n) {return Math.round(n*context.getResources().getDisplayMetrics().density);}
    GradientDrawable shape(int color,int radius) {
        GradientDrawable g=new GradientDrawable();
        g.setColor(color);g.setCornerRadius(dp(radius));return g;
    }
    LinearLayout box(LinearLayout parent) {
        LinearLayout layout=new LinearLayout(context);
        layout.setOrientation(LinearLayout.VERTICAL);
        if (parent!=null) parent.addView(layout,-1,-2);
        return layout;
    }
    LinearLayout row(LinearLayout parent) {
        LinearLayout layout=box(parent);
        layout.setOrientation(LinearLayout.HORIZONTAL);
        layout.setGravity(Gravity.CENTER_VERTICAL);
        return layout;
    }
    LinearLayout card(LinearLayout parent) {
        LinearLayout panel=box(parent);
        panel.setBackground(shape(WHITE,18));
        panel.setPadding(dp(16),dp(11),dp(16),dp(14));
        ((LinearLayout.LayoutParams)panel.getLayoutParams()).topMargin=dp(14);
        return panel;
    }
    TextView text(LinearLayout parent,String title,int size,int color,boolean bold) {
        TextView v=new TextView(context);
        v.setText(title);v.setTextSize(size);v.setTextColor(color);
        if (bold) v.setTypeface(Typeface.DEFAULT_BOLD);
        v.setPadding(0,dp(4),0,dp(4));parent.addView(v,-1,-2);
        return v;
    }
    void heading(LinearLayout parent,String title) { text(parent,Lang.t(title),17,INK,true); }
    void note(LinearLayout parent,String value) { text(parent,Lang.t(value),14,GRAY,false); }
    void style(Button b,int bg,int fg,int radius) {
        b.setBackground(new RippleDrawable(android.content.res.ColorStateList.valueOf(0x28215ae1),shape(bg,radius),null));
        b.setTextColor(fg);
    }
    Button button(LinearLayout parent,String title,boolean primary,View.OnClickListener action) {
        Button b=new Button(context);
        b.setAllCaps(false);b.setText(Lang.t(title));b.setTextSize(15);b.setTypeface(Typeface.DEFAULT_BOLD);
        style(b,primary?BLUE:LIGHT,primary?WHITE:BLUE,12);
        b.setStateListAnimator(null);b.setOnClickListener(action);
        b.setPadding(dp(12),dp(10),dp(12),dp(10));b.setMinHeight(dp(48));b.setMinimumHeight(dp(48));
        LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(-1,-2);
        params.topMargin=dp(8);parent.addView(b,params);return b;
    }
    void weighted(View v,int gap) {
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,-2,1);
        p.leftMargin=dp(gap);v.setLayoutParams(p);
    }
    Button[] segments(LinearLayout parent,String[] labels,IntConsumer select) {
        LinearLayout group=row(parent);
        group.setBackground(shape(BG,13));int pad=dp(4);
        group.setPadding(pad,pad,pad,pad);
        ((LinearLayout.LayoutParams)group.getLayoutParams()).topMargin=dp(6);
        Button[] buttons=new Button[labels.length];
        for (int i=0;i<labels.length;i++) {
            final int index=i;
            Button b=buttons[i]=button(group,labels[i],false,v->select.accept(index));
            b.setPadding(dp(2),0,dp(2),0);b.setSingleLine();
            b.setAutoSizeTextTypeUniformWithConfiguration(11,15,1,TypedValue.COMPLEX_UNIT_SP);
            LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(0,dp(46),1);
            if(i>0) params.leftMargin=dp(4);
            b.setLayoutParams(params);
        }
        return buttons;
    }
    void select(Button[] group,int index) {
        for(int i=0;i<group.length;i++) {
            boolean active=i==index;
            group[i].setSelected(active);
            style(group[i],active?BLUE:BG,active?WHITE:GRAY,10);
        }
    }
    Button tab(LinearLayout nav,String label,int icon,View.OnClickListener action) {
        Button tab=button(nav,label,false,action);
        weighted(tab,nav.getChildCount()>1?8:0);
        tab.setCompoundDrawablesWithIntrinsicBounds(icon,0,0,0);
        tab.setCompoundDrawablePadding(dp(8));
        tab.setPadding(dp(15),dp(9),dp(15),dp(9));
        tab.setGravity(Gravity.CENTER);
        return tab;
    }
    void selectTab(Button tab,boolean selected) {
        tab.setSelected(selected);style(tab,selected?LIGHT:WHITE,selected?BLUE:GRAY,14);
        tab.getCompoundDrawables()[0].mutate().setTint(selected?BLUE:GRAY);
    }
    final class Meter extends View {
        private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        private float value;
        private final boolean playback;
        Meter(boolean playback) { super(context); this.playback=playback; }
        @Override protected void onDraw(Canvas canvas) {
            int peak=playback?(SystemClock.elapsedRealtime()-MicService.lastAudio>250?0:MicService.speakerPeak):MicService.peak;
            double db=20*Math.log10(Math.max(1,peak)/32768.0);
            value=MicService.live && !(playback?MicService.silenced:MicService.muted)?Math.max(value*.78f,(float)(1+db/54)):0;
            int tint=playback?0xff85baff:GREEN;
            paint.setTextSize(dp(12));paint.setColor(tint);
            canvas.drawText(playback?Lang.t("电脑声音"):Lang.t("麦克风"),0,getHeight()/2f+dp(4),paint);
            float width=(getWidth()-dp(62))/30f;
            for (int i=0;i<30;i++) {
                paint.setColor(i<value*30?tint:0xff32465e);
                float x=dp(62)+i*width;
                canvas.drawRoundRect(x,dp(8),x+width*.62f,getHeight()-dp(7),dp(2),dp(2),paint);
            }
        }
    }

}
