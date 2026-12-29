package app.trisolar.sky;

import android.app.*;
import android.content.*;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.*;
import android.util.TypedValue;
import android.view.*;
import android.widget.*;

public final class Control extends Activity {
    static final int NIGHT=0xff090f1b, CARD=0xff162438, ACTIVE=0xff21485d,
        WHITE=0xffe9f2ff, MUTE=0xffa1bad2, CYAN=0xff84dfee;
    static final String[] TABS={"桌面","背景","演算","尾迹","天象","统计"};
    World world;
    SkyPaint art;
    Preview preview;
    SharedPreferences prefs;
    LinearLayout panel;
    ScrollView scroll;
    TextView status;
    TextView[] tabs;
    int page,body=3,compact;
    long last,update;
    LayoutEditor editor;
    OrbitEditor spatial;
    // Keep API 33 types out of the activity's fields on Android 12.
    Runnable detachBack;
    boolean saving;
    final class Preview extends View {
        final Runnable tick=this::invalidate;
        long shownTime=-1;
        Preview(){super(Control.this);}
        @Override protected void onDraw(Canvas c){
            if(world==null||art==null)return;
            long t=SystemClock.uptimeMillis();
            boolean running=isResumed&&hasWindowFocus()&&editor==null;
            if(running)world.step(last==0?0:Math.min(.15,(t-last)*.001),true);
            last=t;
            if(editor!=null)editor.draw(c,t,getWidth(),getHeight());
            else art.draw(c,t,getWidth(),getHeight());
            long timeKey=Orbit.durationKey(world.now.time/Flight.DAY);
            if(timeKey!=shownTime||t>=update){
                Orbit o=world.now;
                shownTime=timeKey;
                if(world.demo>=13)status.setText(world.title()+"   ·   "+(art.en?"Trajectory preview":"轨迹预览"));
                else status.setText((world.demo<0?"实况预览":world.demo==7?"近掠演算":world.demo>=10&&world.preroll>0?"准备演化预览":world.title())+"   ·   "+o.era()+"   ·   "+Orbit.durationText(timeKey,art.en,art.groupYears)+
                    (page==4?"\nα "+(int)Math.toDegrees(o.alt[0])+"°     β "+(int)Math.toDegrees(o.alt[1])+"°     γ "+(int)Math.toDegrees(o.alt[2])+"°     大气 "+Math.round(o.air*100)+" %":""));
                update=t+500;
            }
            removeCallbacks(tick);
            if(!running)return;
            if(world.demo<0&&(World.paused||world.awaiting())){
                if(art.show(0)||art.show(1))postDelayed(tick,RunPolicy.clockDelay(System.currentTimeMillis()));
            }else{
                long cost=SystemClock.uptimeMillis()-t;
                int fps=RunPolicy.fps(world.fps,saving&&world.on("powerAware"),true);
                // Keep input responsive when the software preview is slower than the requested rate.
                postDelayed(tick,Math.max(Math.max(8,cost/2),1000/fps-cost));
            }
        }
        @Override public boolean onTouchEvent(MotionEvent e){
            if(editor!=null&&art!=null)return editor.touch(e);
            return super.onTouchEvent(e);
        }
    }
    boolean isResumed;
    @Override public void onCreate(Bundle b){
        super.onCreate(b);prefs=World.settings(this);
        if(b!=null){page=b.getInt("tab");body=b.getInt("body",3);}
    }
    @Override public void onSaveInstanceState(Bundle b){super.onSaveInstanceState(b);b.putInt("tab",page);b.putInt("body",body);}
    @Override public void onStart(){
        super.onStart();world=new World(this,false);
        LinearLayout root=column();
        root.setPadding(dp(14),dp(8),dp(14),dp(6));root.setBackgroundColor(NIGHT);
        LinearLayout header=row(root);
        header.addView(label("三体星轨",21,WHITE),weighted(52,1));
        button(header,"设为动态壁纸",true,this::apply);
        preview=new Preview();
        compact=dp(Math.min(212,getResources().getConfiguration().screenHeightDp/4));
        root.addView(preview,-1,compact);
        preview.setContentDescription("点击放大或缩小星系预览");
        preview.setOnClickListener(v->{
            boolean expand=scroll.getVisibility()==View.VISIBLE;
            scroll.setVisibility(expand?View.GONE:View.VISIBLE);
            preview.setLayoutParams(new LinearLayout.LayoutParams(-1,expand?0:compact,expand?1:0));
        });
        status=label("",12,MUTE);status.setGravity(Gravity.CENTER);root.addView(status,-1,-2);
        LinearLayout nav=row(root);tabs=new TextView[TABS.length];
        for(int i=0;i<TABS.length;i++){
            final int n=i;tabs[i]=button(nav,TABS[i],false,()->select(n));
            tabs[i].setTextSize(13);tabs[i].setPadding(0,0,0,0);
        }
        scroll=new ScrollView(this);root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        panel=column();scroll.addView(panel,-1,-2);setContentView(root);
        if(Build.VERSION.SDK_INT>=35)root.setOnApplyWindowInsetsListener((v,insets)->{
            Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(dp(14)+bars.left,dp(6)+bars.top,dp(14)+bars.right,dp(4)+bars.bottom);return insets;
        });
        select(page);
    }
    @Override public void onResume(){
        super.onResume();isResumed=true;last=update=0;
        saving=((PowerManager)getSystemService(POWER_SERVICE)).isPowerSaveMode();
        preview.invalidate();if(page==5)poll.run();
    }
    @Override public void onPause(){isResumed=false;preview.removeCallbacks(preview.tick);panel.removeCallbacks(poll);super.onPause();}
    @Override public void onWindowFocusChanged(boolean focus){
        super.onWindowFocusChanged(focus);
        if(preview==null)return;
        if(focus){last=0;preview.invalidate();}
        else preview.removeCallbacks(preview.tick);
    }
    @Override public void onBackPressed(){if(editor!=null)select(0);else super.onBackPressed();}
    @android.annotation.TargetApi(33)
    void enableLayoutBack(){
        android.window.OnBackInvokedDispatcher dispatcher=getOnBackInvokedDispatcher();
        android.window.OnBackInvokedCallback back=()->select(0);
        dispatcher.registerOnBackInvokedCallback(android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,back);
        detachBack=()->dispatcher.unregisterOnBackInvokedCallback(back);
    }
    void clearLayoutBack(){if(detachBack!=null){detachBack.run();detachBack=null;}}
    @Override public void onStop(){
        if(spatial!=null){spatial.dismiss();spatial=null;}
        clearLayoutBack();super.onStop();if(art!=null)art.close();world=null;art=null;editor=null;
        setContentView(new View(this));panel=null;scroll=null;preview=null;status=null;tabs=null;shown=null;
    }
    int dp(float v){return Math.round(v*getResources().getDisplayMetrics().density);}
    LinearLayout column(){LinearLayout l=new LinearLayout(this);l.setOrientation(LinearLayout.VERTICAL);return l;}
    LinearLayout row(LinearLayout parent){LinearLayout l=new LinearLayout(this);l.setGravity(Gravity.CENTER_VERTICAL);parent.addView(l,-1,-2);return l;}
    LinearLayout.LayoutParams weighted(int h,int weight){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,dp(h),weight);p.setMargins(dp(2),dp(3),dp(2),dp(3));return p;
    }
    TextView label(String text,int size,int color){
        TextView v=new TextView(this);v.setText(get("english",0)==1?Terms.UI(text):text);v.setTextColor(color);v.setTextSize(TypedValue.COMPLEX_UNIT_SP,size);
        v.setGravity(Gravity.CENTER_VERTICAL);v.setPadding(dp(3),dp(6),dp(3),dp(6));return v;
    }
    void style(TextView t,boolean active){
        GradientDrawable bg=new GradientDrawable();bg.setColor(active?ACTIVE:CARD);bg.setCornerRadius(dp(9));
        t.setBackground(bg);t.setTextColor(active?CYAN:WHITE);t.setSelected(active);
    }
    TextView button(LinearLayout box,String title,boolean active,Runnable action){
        TextView b=label(title,14,WHITE);style(b,active);b.setGravity(Gravity.CENTER);b.setFocusable(true);
        b.setOnClickListener(v->{action.run();if(preview!=null)preview.invalidate();});box.addView(b,weighted(43,1));return b;
    }
    void hint(String s){panel.addView(label(s,12,MUTE),-1,-2);}
    void title(String s){panel.addView(label(s,14,CYAN),-1,-2);}
    int get(String k,int fallback){return k.equals("pause")?(World.paused?1:0):prefs.getInt(k,fallback);}
    void refresh(){if(world!=null){world.configure();if(art!=null)art.configure();preview.invalidate();}}
    void put(String k,int n){
        if(k.equals("endFocus"))world.previewFocus=false;
        if(k.equals("pause")){World.paused=n!=0;SkyService.sessionChanged();}
        else if(k.equals("minimal")){
            prefs.edit().putInt(k,n).putInt("clean",0).apply();select(0);
        }else if(k.equals("cage"))prefs.edit().putInt("evolution",Evolution.Loop).putInt(k,n).apply();
        else prefs.edit().putInt(k,n).apply();
        if(k.equals("english")){recreate();return;}
        refresh();
    }
    void toggle(String text,String key,int def){
        Switch s=new Switch(this);s.setText(get("english",0)==1?Terms.UI(text):text);s.setTextSize(15);s.setTextColor(WHITE);
        s.setChecked(get(key,def)==1);s.setOnCheckedChangeListener((v,on)->put(key,on?1:0));panel.addView(s,-1,dp(47));
    }
    void slider(String name,String key,int def,int lo,int hi,String unit){
        LinearLayout line=row(panel);TextView value=label("",13,CYAN);
        line.addView(label(name,14,WHITE),weighted(48,3));
        SeekBar bar=new SeekBar(this);line.addView(bar,weighted(48,6));
        value.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);line.addView(value,weighted(48,2));
        bar.setMax(hi-lo);int n=get(key,def);bar.setProgress(n-lo);value.setText(n+unit);
        bar.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            boolean dragging;
            public void onProgressChanged(SeekBar b,int p,boolean manual){
                value.setText((p+lo)+unit);
                if(manual&&!dragging)put(key,p+lo);
                else if(manual&&editor!=null)editor.slide(key,p+lo);
            }
            public void onStartTrackingTouch(SeekBar b){dragging=true;}
            public void onStopTrackingTouch(SeekBar b){dragging=false;put(key,b.getProgress()+lo);}
        });
    }
    void choose(String heading,String key,int def,String[] items){
        LinearLayout line=row(panel);line.addView(label(heading,15,WHITE),weighted(46,1));
        button(line,items[get(key,def)]+"  ▾",false,()->new AlertDialog.Builder(this).setTitle(heading)
            .setSingleChoiceItems(items,get(key,def),(dialog,i)->{
                if(key.equals("bg")&&i==5){pick();dialog.dismiss();return;}
                if(key.equals("evolution")&&i!=Evolution.Loop)prefs.edit().putInt(key,i).putInt("cage",0).apply();else if(key.equals("massModel"))prefs.edit().putInt(key,i).putInt("config",get("config",0)+1).apply();else if(key.equals("mode"))prefs.edit().remove("rows").remove("custom").putInt("config",get("config",0)+1).putInt("mode",i).apply();else put(key,i);refresh();dialog.dismiss();select(page);
            }).show());
    }
    void select(int i){
        if(editor!=null){
            clearLayoutBack();
            preview.getLayoutParams().height=compact;preview.requestLayout();
            preview.setContentDescription("点击放大或缩小星系预览");
            last=0;
        }
        editor=null;
        if(scroll.getVisibility()!=View.VISIBLE)preview.performClick();
        int y=page==i?scroll.getScrollY():0;page=i;panel.removeAllViews();
        for(int j=0;j<tabs.length;j++)style(tabs[j],j==i);
        panel.removeCallbacks(poll);shown=null;
        if(i==5&&art!=null){preview.removeCallbacks(preview.tick);art.close();art=null;}
        if(i!=5&&art==null){art=new SkyPaint(world);last=0;}
        preview.setVisibility(i==5?View.GONE:View.VISIBLE);
        status.setVisibility(i==5?View.GONE:View.VISIBLE);
        if(i==0)elements();else if(i==1)skies();else if(i==2)motion();else if(i==3)trails();else if(i==4)events();
        else {statistics();if(isResumed)poll.run();}
        scroll.post(()->{if(scroll!=null)scroll.scrollTo(0,y);});update=0;preview.invalidate();
    }
    void elements(){
        LinearLayout bar=row(panel);
        button(bar,"完整信息",false,()->layout(World.DEFAULT));
        button(bar,"只留时钟",false,()->layout(0xe003));
        button(bar,get("clean",0)==0?"隐藏信息":"恢复信息",false,()->{put("clean",1-get("clean",0));select(0);});
        toggle("简约模式","minimal",1);
        toggle(get("english",0)==1?"Group years":"年份分段显示","groupYears",1);
        hint(get("english",0)==1?"12,500.65 yr  /  12500.65 yr":"开启显示 1万2千500.65 年，关闭显示 12500.65 年。");
        LinearLayout tools=row(panel);
        button(tools,get("english",0)==1?"Edit layout":"布局设置",true,()->{
            if(world.demo>=0)world.example(-1,false);
            if(Build.VERSION.SDK_INT>=33)enableLayoutBack();
            editor=new LayoutEditor(this);editor.show(0);
        });
        button(tools,get("english",0)==1?"Save preview":"保存预览图",false,this::export);
        bodyColors();
        slider("不透明度","opacity",100,10,100,"%");
        hint("更改自动保存。隐藏天体时，相应的标记和尾迹也会隐藏。");
        LinearLayout line=null;
        for(int j=0;j<World.ELEMENTS.length;j++){
            if(j%2==0)line=row(panel);
            final int bit=1<<j;
            CheckBox b=new CheckBox(this);b.setText(get("english",0)==1?Terms.UI(World.ELEMENTS[j]):World.ELEMENTS[j]);b.setTextColor(WHITE);b.setTextSize(14);
            b.setChecked((get("elements",World.DEFAULT)&bit)!=0&&
                (bit>=8192||(get("clean",0)==0&&(bit<8||get("minimal",1)==0))));
            b.setOnCheckedChangeListener((v,on)->{
                int old=get("elements",World.DEFAULT);
                if((get("clean",0)>0&&bit<8192)||(get("minimal",1)!=0&&bit>=8&&bit<8192))layout(on?old|bit:old&~bit);
                else {put("elements",on?old|bit:old&~bit);if(bit==64)select(0);}
            });
            line.addView(b,weighted(42,1));
        }
        Switch inset=new Switch(this);
        inset.setText(get("english",0)==1?"Close pair inset · speed bars":"近星观测窗 · 跟随速度条");
        inset.setTextColor(WHITE);inset.setTextSize(15);
        inset.setChecked(get("pairInset",1)!=0&&get("minimal",1)==0&&get("clean",0)==0&&(get("elements",World.DEFAULT)&64)!=0);
        inset.setOnCheckedChangeListener((v,on)->{
            put("pairInset",on?1:0);
            if(on)layout(get("elements",World.DEFAULT)|64);
        });
        panel.addView(inset,-1,dp(47));
    }
    void bodyColors(){
        title(get("english",0)==1?"Body colors":"天体配色");
        LinearLayout line=row(panel);
        String[] labels={"α","β","γ",get("english",0)==1?"Planet":"行星"};
        for(int i=0;i<4;i++){
            final int j=i;
            String key="body"+j;
            int color=get(key,SkyPaint.COLORS[j]);
            TextView swatch=button(line,labels[j],false,()->{
                EditText input=new EditText(this);input.setSingleLine();
                input.setText(String.format("#%06X",color&0xffffff));input.selectAll();
                new AlertDialog.Builder(this).setView(input).setTitle(labels[j]+"   /   #RRGGBB")
                  .setNegativeButton(android.R.string.cancel,null)
                  .setNeutralButton(get("english",0)==1?"Reset":"本星原色",(d,k)->{
                      prefs.edit().remove(key).apply();refresh();select(0);
                  }).setPositiveButton(android.R.string.ok,(d,k)->{
                      String hex=input.getText().toString().trim();
                      if(!hex.matches("#?[0-9a-fA-F]{6}")){note("颜色格式应为 #RRGGBB");return;}
                      put(key,Color.parseColor(hex.startsWith("#")?hex:"#"+hex));select(0);
                  }).show();
            });
            swatch.setBackgroundColor(color);
            swatch.setTextColor(Color.red(color)*299+Color.green(color)*587+Color.blue(color)*114>152000?NIGHT:WHITE);
        }
    }
    void layout(int bits){
        SharedPreferences.Editor edit=prefs.edit().putInt("clean",0).putInt("elements",bits);
        edit.putInt("minimal",0).apply();refresh();select(0);
    }
    void skies(){
        choose("宇宙背景","bg",0,World.SKIES);
        button(row(panel),"自定义纯色  /  #RRGGBB",false,()->{
            EditText input=new EditText(this);input.setSingleLine();input.setText(String.format("#%06X",get("solid",0)));
            new AlertDialog.Builder(this).setView(input).setTitle("输入颜色").setNegativeButton("取消",null)
              .setPositiveButton("应用",(d,i)->{try{int rgb=Color.parseColor(input.getText().toString().trim());
                    prefs.edit().putInt("solid",rgb&0xffffff).putInt("bg",4).apply();refresh();select(1);
                }catch(IllegalArgumentException e){note("颜色格式应为 #RRGGBB");}}).show();
        });
        choose("背景解码上限","quality",0,new String[]{"省内存 · 480","标准 · 960","高清 · 1440"});
        slider("底图亮度","light",100,0,100,"%");slider("星点密度","density",70,0,150,"%");
        slider("星点亮度","starLight",70,0,150,"%");slider("漂移速度","drift",15,0,100,"%");
        toggle("星点闪烁","blink",1);toggle("完整显示底图","fit",0);
        LinearLayout line=row(panel);button(line,"选择本地图片",false,this::pick);
        button(line,"恢复经典银河",false,()->{
            SharedPreferences.Editor e=prefs.edit();for(String k:new String[]{"bg","quality","light","density","starLight","drift","blink","fit"})e.remove(k);
            e.apply();refresh();select(1);
        });
        hint("背景按需缩小，星球和文字按屏幕尺寸绘制。图片不可用时临时使用微光银河。");
    }
    Switch rule(LinearLayout box,String label,boolean checked){
        Switch v=new Switch(this);
        v.setText(label);v.setTextColor(WHITE);v.setTextSize(15);v.setChecked(checked);
        box.addView(v,-1,dp(48));return v;
    }
    EditText ruleYears(LinearLayout box,Switch sw,int years,boolean en){
        LinearLayout line=row(box);
        EditText value=new EditText(this);
        value.setInputType(android.text.InputType.TYPE_CLASS_NUMBER);
        value.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(3)});
        value.setText(String.valueOf(years));value.setTextColor(CYAN);value.setGravity(Gravity.CENTER);
        value.setContentDescription(sw.getText()+(en?" years":"年限"));value.setEnabled(sw.isChecked());
        sw.setOnCheckedChangeListener((button,on)->value.setEnabled(on));
        line.addView(value,dp(78),dp(46));line.addView(label(en?"simulated years (1–999)":"模拟年（1 至 999）",13,MUTE));
        return value;
    }
    void restartRules(boolean en){
        LinearLayout box=column();box.setPadding(dp(16),dp(12),dp(16),dp(8));box.setBackgroundColor(NIGHT);
        ScrollView pageView=new ScrollView(this);pageView.addView(box);
        Switch planet=rule(box,en?"Planet destroyed":"行星被吞噬或完全解体",world.on("restartPlanet"));
        box.addView(label(en?"Off holds the last frame until tapped.":"关闭后停在终局，点击提示再重启。",12,MUTE));
        Switch death=rule(box,en?"Civilization lost":"文明毁灭",!world.on("keepAfterDeath"));
        Switch breakup=rule(box,en?"Triple disrupted in Novel mode":"三星瓦解 · 小说模式",world.on("restartBreakup"));
        box.addView(label(en?"Host exchange only, excluding custom starts":"仅限「主星更替」，不含自定义初值",14,CYAN));
        Switch random=rule(box,en?"Random starting positions and velocities":"新星系随机初值",world.on("randomExchange"));
        box.addView(label(en?"No screening for host changes. Off uses the 8 examples.":"每轮随机生成位置和速度，不筛选是否换主。关闭后使用原 8 组。",12,MUTE));
        Switch runaway=rule(box,en?"Planet escape in Novel mode":"行星持续逃逸 · 小说模式",world.on("restartRunaway"));
        box.addView(label(en?"Far from all stars with excess speed for 3 years.":"远离全部恒星且以超出逃逸门槛的速度持续向外至少 3 年。",12,MUTE));
        Switch drift=rule(box,en?"No confirmed host":"连续未被主星捕获",get("restartDrift",0)==1);
        EditText driftTime=ruleYears(box,drift,get("driftYears",5),en);
        Switch stay=rule(box,en?"Same host continuously":"持续环绕同一主星",get("restartSameHost",0)==1);
        EditText stayTime=ruleYears(box,stay,get("sameHostYears",10),en);
        box.addView(label(en?"Capture resets drift. Release resets the stay. Manual restart overrides all rules.":
            "捕获后清零漂移时间，脱离后清零环绕时间。开启「终局后手动重启」会等待点击。",12,MUTE));
        AlertDialog d=new AlertDialog.Builder(this).setTitle(en?"Restart rules":"自动重启条件").setView(pageView)
            .setNegativeButton(en?"Cancel":"取消",null).setPositiveButton(en?"Apply":"应用设置",null).show();
        d.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            for(EditText f:new EditText[]{driftTime,stayTime}){
                if(!f.isEnabled())continue;
                if(f.length()==0||Integer.parseInt(f.getText().toString())<1){
                    f.setError(en?"Enter 1–999":"请输入 1 至 999");f.requestFocus();return;
                }
            }
            SharedPreferences.Editor e=prefs.edit().putInt("restartPlanet",planet.isChecked()?1:0)
                .putInt("keepAfterDeath",death.isChecked()?0:1).putInt("restartBreakup",breakup.isChecked()?1:0)
                .putInt("randomExchange",random.isChecked()?1:0).putInt("restartRunaway",runaway.isChecked()?1:0)
                .putInt("restartDrift",drift.isChecked()?1:0).putInt("restartSameHost",stay.isChecked()?1:0);
            if(drift.isChecked())e.putInt("driftYears",Integer.parseInt(driftTime.getText().toString()));
            if(stay.isChecked())e.putInt("sameHostYears",Integer.parseInt(stayTime.getText().toString()));
            e.apply();d.dismiss();refresh();select(page);
        });
    }
    void motion(){
        boolean en=get("english",0)==1;
        title(en?"Wallpaper":"壁纸运行方式");
        choose(en?"When hidden":"桌面不可见时","covered",RunPolicy.LOW,en?
            new String[]{"Keep running","Pause · Fast","Pause · Low RAM"}:
            new String[]{"后台继续演算","暂停 · 快速恢复","暂停 · 省内存"});
        String[] tips=en?new String[]{"Simulation only while the screen is on. Uses more battery.",
            "Pause time and keep the background ready.","Pause time. Release graphics after 3 seconds."}:
            new String[]{"亮屏时只演算不绘制，耗电较高。系统回收服务后停止。",
            "暂停演算与绘制，保留底图，回到桌面时快速恢复。",
            "暂停演算与绘制，3 秒后释放绘图资源。快速切换时保留底图。"};
        hint(tips[get("covered",RunPolicy.LOW)]);
        toggle(en?"Battery saver · cap at 15 fps":"跟随系统省电模式，限制到 15 帧","powerAware",1);
        choose("帧率上限","fps",3,new String[]{"10 fps","15 fps","24 fps","30 fps","60 fps"});
        toggle("暂停实况","pause",0);
        hint(en?"Screen off pauses every mode.":"熄屏后三种模式都停止，返回后不补算。1× 每秒约 49 个模拟日。");
        LinearLayout guide=row(panel);
        for(int i=0;i<3;i++){
            final int page=i;
            String name=(en?new String[]{"Orbits","Camera","Evolution"}:new String[]{"轨道说明","视角说明","演化说明"})[i];
            button(guide,name,false,()->new AlertDialog.Builder(this).setMessage(Seeds.guide(page+(en?3:0))).setPositiveButton(en?"Close":"知道了",null).show());
        }
        choose("轨道模式","mode",0,World.MODES);
        int def=get("cage",0)==1?Evolution.Loop:Evolution.Novel;
        choose(en?"Evolution":"星系演化","evolution",def,en?new String[]{"Novel","Natural","Loop"}:new String[]{"小说模式","自然演化","循环观赏"});
        hint((en?new String[]{"Restart on sustained stellar escape if enabled.","Continue after stellar escape.","End at the observation radius."}:
            new String[]{"越界继续运行。三星瓦解后默认换组，可在自动重启条件中关闭。","允许恒星逃逸、行星流浪。碰撞、吞噬和完全解体仍结束本轮。","超过观测半径即结束，可在实验室启用反射边界。"})[get("evolution",def)]);
        button(row(panel),en?"Restart rules":"自动重启条件",false,()->restartRules(en));
        toggle(en?"After loss: run on":"文明毁灭后继续演化","keepAfterDeath",1);
        hint(en?"On allows rebirth after about 0.60 years at the earliest. Off ends the system on extinction.":"脱水者可长期休眠。干仓焚毁后，开启此项且环境适宜时最快约 0.60 年重生，关闭则结束本轮。");
        if(world.view==AutoFrame.CenteredZoom)hint(en?"Centered zoom always fits all four bodies.":"居中缩放下始终开启四星自动入镜。");
        else{
            toggle(en?"Fit all four":"四星自动入镜","fitBodies",1);
            hint(en?"Pan before zooming out. Fixed view stays locked.":"靠近边缘时先平移，放不下再拉远。固定视角不受影响。");
        }
        toggle(en?"Track off-screen bodies":"远距天体指示","beacons",1);
        hint(en?"Distance to barycentre. ↗ outward, ↘ inward.":"屏外标记显示方位和距质心距离。↗ 远离，↘ 靠近。");
        title(en?"Orbit replay · 14 s":"演化预览  ·  每段 14 秒");
        LinearLayout paths=row(panel);
        for(int j=0;j<3;j++){
            final int id=j;
            button(paths,en?new String[]{"Return","Host","Breakup"}[j]:World.PATHS[j],false,()->{world.example(10+id,false);update=0;preview.invalidate();});
        }
        hint(World.INTRO[get("mode",0)]);
        if(get("custom",0)==0&&(get("mode",0)==0||get("mode",0)==2)){
            choose("天体质量","massModel",1,new String[]{"旧版质量","小说近似","南门二参考"});
            hint(new String[]{"恒星 1.12 / 0.84 / 1.06，行星 1 地球质量。","假设三颗恒星各 1 个太阳质量，行星 1 个地球质量。","恒星 1.0788 / 0.9092 / 0.1221，行星取比邻星 b 质量下限 1.07。仅参考质量。"}[get("massModel",1)]);
        }
        choose("时间流速","speed",2,new String[]{"0.25 ×","0.5 ×","1 ×","2 ×","4 ×","8 ×","0.002 × 慢放"});
        choose("观测视角","view",get("rotate",0),en?new String[]{"Fixed","Orbit","Follow touch","Centered zoom"}:
            new String[]{"固定视角","缓慢环绕","跟随触摸","居中缩放"});
        if(world.view==0)hint(en?"Fixed center and scale keep past positions in place.":"锁定中心与比例，旧尾迹保持原位。");
        else if(world.view==1)hint(en?"One turn in 150 s with automatic framing.":"约 150 秒转一圈，自动取景。");
        else if(world.view==AutoFrame.CenteredZoom)hint(en?"Slow orbit with a fixed centre and automatic zoom.":"两圈固定在屏幕正中，缓慢环绕并自动缩放。");
        else hint("在主屏滑动改变视角，部分桌面会拦截触摸事件。");
        toggle(get("english",0)==1?"Auto close-up":"自动终结特写","endFocus",0);
        LinearLayout views=row(panel);
        button(views,"预览终结特写",false,()->{world.example(8,false);world.previewFocus=true;update=0;});
        button(views,"回到实况",false,()->{world.example(-1,false);update=0;});
        LinearLayout endings=row(panel);
        for(int i=0;i<3;i++){
            final int id=13+i;
            button(endings,en?new String[]{"Escape","Collision","Breakup"}[i]:new String[]{"行星逃逸","恒星相撞","三星瓦解"}[i],
                false,()->{world.example(id,false);update=0;});
        }
        button(row(panel),"生成新星系",false,()->{World.selection++;prefs.edit().remove("rows").remove("custom").apply();SkyService.sessionChanged();refresh();select(2);});
        hint(en?"Generating a system or restarting with new initial values clears the ranking, logs and counts.":"生成新星系或修改初值重开，两个编号从 01 开始，清空排行、日志和统计。");
        lab();
        hint("仅保存设置。每次启动从第 0 年开始。终局后换代保留记录，熄屏暂停。");
    }
    void seedEditor(){
        LinearLayout box=column();box.setPadding(dp(12),0,dp(12),0);
        box.addView(label("四行依次为 α、β、γ、行星。每行填质量、XYZ 位置（AU）、XYZ 速度（km/s）。恒星质量用太阳，行星用地球。可长按复制或粘贴。",13,MUTE));
        EditText rows=new EditText(this);
        rows.setTextColor(WHITE);rows.setTextSize(12);rows.setMinLines(5);rows.setMaxLines(10);
        rows.setTypeface(Typeface.MONOSPACE);
        Orbit base=world.create(world.mode,world.demo<0?world.now.seed:world.live.seed,0,false);
        rows.setText(prefs.getString("rows",base.elements()));box.addView(rows,-1,-2);
        AlertDialog dlg=new AlertDialog.Builder(this).setTitle("文明种子  /  Civ seed").setView(box)
          .setPositiveButton("应用",null).setNegativeButton("取消",null)
          .setNeutralButton("使用预设",(d,i)->{prefs.edit().remove("rows").remove("custom").putInt("config",get("config",0)+1).apply();refresh();select(2);}).show();
        dlg.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            String text=rows.getText().toString();
            if(!Orbit.parse(text,new Flight())){rows.setError("需 28 个数字，质量 0.08 到 10，其余绝对值 ≤ 500，天体不能重叠");return;}
            prefs.edit().putString("rows",text).putInt("custom",1).putInt("config",get("config",0)+1).apply();
            dlg.dismiss();refresh();select(2);
        });
    }
    void lab(){
        title("演算实验室  /  Orbit Lab");
        button(row(panel),get("english",0)==1?"3D placement":"三维摆放",true,()->{
            String rows=get("custom",0)==1?prefs.getString("rows",null):null;
            if(rows==null)rows=world.create(world.mode,world.demo<0?world.now.seed:world.live.seed,0,false).elements();
            spatial=new OrbitEditor(this,rows);
            spatial.setOnDismissListener(d->spatial=null);spatial.show();
        });
        button(row(panel),get("custom",0)==0?"编辑文明种子":"自定义初值已开启 · 编辑或恢复",false,this::seedEditor);
        toggle(get("english",0)==1?"Manual restart":"终局后手动重启","manual",0);
        if(get("evolution",get("cage",0)==1?2:0)==Evolution.Loop&&get("mode",0)!=4)toggle("引力牢笼 · 人为反射边界","cage",0);
        slider("边界 0.01 AU","range",1075,100,5000,"");
        for(int j=0;j<3;j++)slider("光度 × "+Orbit.HOST[j],"L"+j,100,0,500,"%");
        hint("位置以质心为原点。光度按各星本征值的百分比设置，调整后续算。");
        toggle("桌面英文  /  English HUD","english",0);
        toggle("物理检查提示","audit",1);
        toggle("轻触时钟打开控制中心","clockTap",1);
        title("近掠演算  /  仅预览");
        String[] labels={"部分剥离","恒星吞噬","完整幸存","潮汐解体"};
        LinearLayout line=null;
        for(int i=0;i<4;i++){
            int n=i;if(i%2==0)line=row(panel);
            button(line,labels[n],false,()->{world.encounterDemo(9001+n);update=0;});
        }
        hint("日长约 24 小时。红矮星、普通恒星、白矮星的近掠初值不同，结局由粒子计算决定。");
        button(row(panel),"返回实况",true,()->{world.example(-1,false);update=0;});
        button(row(panel),"恢复出厂设置",false,()->new AlertDialog.Builder(this).setMessage("还原全部显示设置和初值？")
            .setNegativeButton("取消",null).setPositiveButton("恢复",(d,i)->{
                World.paused=false;World.selection=0;
                prefs.edit().clear().putInt("config",get("config",0)+1).apply();refresh();select(2);
            }).show());
    }
    void trails(){
        LinearLayout line=row(panel);
        for(int i=0;i<4;i++){
            final int j=i;
            button(line,SkyPaint.BODIES[i],i==body,()->{body=j;select(3);});
        }
        toggle("显示尾迹","show"+body,0);
        LinearLayout lengths=row(panel);
        for(int n:new int[]{6,16,31,90}){
            int seconds=n;
            button(lengths,n+" s",get("show"+body,0)==1&&get("length"+body,16)==n,()->{
                prefs.edit().putInt("show"+body,1).putInt("length"+body,seconds).apply();
                refresh();select(3);
            });
        }
        slider("时长","length"+body,16,1,90," 秒");slider("粗细","width"+body,100,25,400,"%");
        slider("亮度","luma"+body,100,10,200,"%");slider("渐隐","fade"+body,100,15,300,"%");
        title("尾迹颜色");LinearLayout colors=row(panel);
        int automatic=get("body"+body,SkyPaint.COLORS[body]);
        for(int color:new int[]{automatic,0xffcef7ff,0xff8196ff,0xffe8a0fb,0xff87ffcd,0xffffa546}){
            final int rgb=color;
            TextView b=button(colors,"●",get("hue"+body,automatic)==color,()->{
                if(rgb==automatic){prefs.edit().remove("hue"+body).apply();refresh();}
                else put("hue"+body,rgb);
                select(3);
            });
            b.setTextColor(rgb);b.setTextSize(21);
        }
        LinearLayout actions=row(panel);
        button(actions,"全部开启",false,()->tails(1));button(actions,"全部关闭",false,()->tails(0));
        button(actions,"#RRGGBB",false,()->{
            String key="hue"+body;
            EditText input=new EditText(this);input.setSingleLine();
            input.setText(String.format("#%06X",get(key,automatic)&0xffffff));input.selectAll();
            new AlertDialog.Builder(this).setView(input).setTitle("尾迹颜色  /  #RRGGBB")
                .setNegativeButton(android.R.string.cancel,null)
                .setNeutralButton("跟随天体",(d,i)->{prefs.edit().remove(key).apply();refresh();select(3);})
                .setPositiveButton(android.R.string.ok,(d,i)->{
                    String hex=input.getText().toString().trim();
                    if(!hex.matches("#?[0-9a-fA-F]{6}")){note("颜色格式应为 #RRGGBB");return;}
                    put(key,Color.parseColor(hex.startsWith("#")?hex:"#"+hex));select(3);
                }).show();
        });
        hint("尾迹记录走过的路径，长度按 1 倍速计算。刚启动时长尾迹需要时间积累。");
    }
    void tails(int n){
        SharedPreferences.Editor e=prefs.edit();for(int i=0;i<4;i++)e.putInt("show"+i,n);
        e.apply();refresh();select(3);
    }
    void events(){
        hint("仅在上方预览区演示，每段约 14 秒。桌面实况不受影响。");
        for(int i=0;i<10;i+=2){
            LinearLayout line=row(panel);
            for(int j=i;j<i+2;j++){
                final int id=j;button(line,Seeds.TITLE[j],false,()->{world.example(id,false);update=0;});
            }
        }
        LinearLayout line=row(panel);
        button(line,"轮播天象",false,()->{world.example(0,true);update=0;});
        button(line,"回到实况",true,()->{world.example(-1,false);update=0;});
    }
    EventCounts shown;
    int revision;
    final Runnable poll=new Runnable(){
        public void run(){
            if(page!=5||panel==null||!isResumed)return;
            if(World.stats!=shown||(shown!=null&&revision!=shown.revision))statistics();
            panel.postDelayed(this,1000);
        }
    };
    void cell(LinearLayout line,String text,int col,boolean header){
        TextView v=label(text,14,header?MUTE:col==2?CYAN:WHITE);
        v.setGravity(Gravity.CENTER_VERTICAL|(col==0?Gravity.START:Gravity.END));
        LinearLayout.LayoutParams p=weighted(1,col==0?3:2);p.height=-2;
        p.topMargin=p.bottomMargin=0;line.addView(v,p);
    }
    void statistics(){
        panel.removeAllViews();shown=World.stats;
        if(shown==null){
            title("等待桌面实况");
            hint("请先设为动态壁纸，回到主屏幕后再查看。预览和演示不参与统计。");
            return;
        }
        revision=shown.revision;
        title(shown.systemLabel(get("english",0)==1));
        int seen=0;for(long n:shown.Total)if(n!=0)seen++;
        LinearLayout bar=row(panel);
        bar.addView(label("本次已观测  "+seen+" / "+shown.Total.length+" 项",15,CYAN),weighted(46,2));
        button(bar,"清零统计",false,()->new AlertDialog.Builder(this).setTitle("清零统计")
            .setMessage("清空本星系和本次运行的全部次数？演算会继续。")
            .setNegativeButton("取消",null).setPositiveButton("清零",(d,i)->{
                if(World.stats!=null)World.stats.Clear();
                if(panel!=null&&page==5)statistics();
            }).show());
        if(World.waiting)button(row(panel),"继续到新星系",true,()->{SkyService.continueAfterEnd();refresh();select(5);});
        if(World.history!=null){
            Chronicle b=World.history;boolean english=get("english",0)==1;title(english?"Ranking · Lifespan / Active":"文明排行 · 延续年数 / 发展年数");
            if(b.Used==0)hint("等待首个文明终结");
            for(int j=0;j<b.Used;j++)hint((j+1)+"    #"+b.Number[j]+"     "+b.durations(j,english,get("groupYears",1)!=0)+"      "+b.End[j]+"    /    "+b.Seed[j]);
            title("文明日志 · 最近记录");
            for(String line:b.Notes)if(line!=null)hint(line);
        }
        hint("只统计桌面实况。选择后台继续演算时，亮屏期间仍可累计。预览与演示不计入，壁纸服务重建后清零。");
        for(int group=0;group<EventCounts.Groups.length;group++){
            LinearLayout header=row(panel);header.setBackgroundColor(CARD);
            cell(header,EventCounts.Groups[group],0,true);cell(header,"本星系",1,true);cell(header,"本次运行",2,true);
            for(int r=0;r<10;r++){
                int id=group*10+r;
                LinearLayout line=row(panel);
                if(r%2!=0)line.setBackgroundColor(0xff0f1929);
                cell(line,EventCounts.Names[id],0,false);
                cell(line,Long.toString(shown.Current[id]),1,false);
                cell(line,Long.toString(shown.Total[id]),2,false);
            }
        }
        hint("持续现象只计一次。文明毁灭按死因分列，行星撕裂单独统计。");
    }
    void apply(){
        try{
            startActivity(new Intent(WallpaperManager.ACTION_CHANGE_LIVE_WALLPAPER)
                .putExtra(WallpaperManager.EXTRA_LIVE_WALLPAPER_COMPONENT,new ComponentName(this,SkyService.class)));
        }catch(ActivityNotFoundException ex){
            try{startActivity(new Intent(WallpaperManager.ACTION_LIVE_WALLPAPER_CHOOSER));}
            catch(ActivityNotFoundException ignored){note("请在系统壁纸设置中选择三体星轨");}
        }
    }
    void note(String s){Toast.makeText(this,s,Toast.LENGTH_LONG).show();}
    // Compress only on request, before the document picker can stop this activity.
    java.io.ByteArrayOutputStream pendingPicture;
    void export(){
        Bitmap image=null;
        try{
            int w=getResources().getDisplayMetrics().widthPixels,h=getResources().getDisplayMetrics().heightPixels;
            float factor=Math.min(1,1280f/Math.max(w,h));
            w=Math.max(1,Math.round(w*factor));h=Math.max(1,Math.round(h*factor));
            image=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
            art.draw(new Canvas(image),SystemClock.uptimeMillis(),w,h);
            pendingPicture=new java.io.ByteArrayOutputStream();
            if(!image.compress(Bitmap.CompressFormat.PNG,100,pendingPicture))throw new IllegalStateException();
            startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).setType("image/png")
                .addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_TITLE,"TrisolarSky.png"),43);
        }catch(RuntimeException | OutOfMemoryError e){pendingPicture=null;note("无法保存预览图");}
        finally{if(image!=null)image.recycle();}
    }
    void pick(){
        try{startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("image/*")
            .addCategory(Intent.CATEGORY_OPENABLE).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION|Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION),42);}
        catch(ActivityNotFoundException e){note("设备没有可用的文件选择器");}
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(request==43){
            java.io.ByteArrayOutputStream bytes=pendingPicture;pendingPicture=null;
            if(result!=RESULT_OK||data==null||data.getData()==null)return;
            if(bytes==null){note("预览已关闭，请重新保存");return;}
            try(java.io.OutputStream out=getContentResolver().openOutputStream(data.getData())){
                bytes.writeTo(out);note("预览图已保存");
            }catch(Exception error){note("无法写入所选位置");}
            return;
        }
        if(request!=42||result!=RESULT_OK||data==null||data.getData()==null)return;
        Uri uri=data.getData();
        try{
            int flag=Intent.FLAG_GRANT_READ_URI_PERMISSION;
            getContentResolver().takePersistableUriPermission(uri,flag);
            String old=prefs.getString("photo","");
            prefs.edit().putString("photo",uri.toString()).putInt("imageId",get("imageId",0)+1).putInt("bg",5).apply();
            if(old.length()>0&&!old.equals(uri.toString()))try{
                getContentResolver().releasePersistableUriPermission(Uri.parse(old),flag);
            }catch(SecurityException ignored){}
            refresh();if(panel!=null)select(1);
        }catch(SecurityException ex){note("图片无法持续读取，请重新选择");}
    }
}
