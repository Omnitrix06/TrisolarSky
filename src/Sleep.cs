using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Trisolar {
    sealed partial class Wallpaper {
        delegate void WindowEvent(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WindowEvent callback,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,IntPtr process);
        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr[] handles,uint timeout,uint mask,uint flags);
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);
        readonly List<IntPtr> hooks=new List<IntPtr>();
        readonly HashSet<IntPtr> watching=new HashSet<IntPtr>();
        WindowEvent notification;
        EventWaitHandle[] commands;
        IntPtr[] handles;
        bool parked;
        double releaseAt,nextGlTrim;

        void LivePanels(bool on){
            if(editor!=null)editor.RefreshLive(on);
            if(observatory!=null)observatory.RefreshLive(on);
            if(countWindow!=null)countWindow.RefreshLive(on);
            if(lab!=null)lab.RefreshLive(on);
        }
        void Recheck(){
            check=pollCommands=0;
            if(parked||covered&&timer.Enabled){timer.Interval=1;timer.Start();}
        }
        void OnWindowEvent(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time){
            if(hooks.Count>0&&(kind==3||obj==0&&child==0&&watching.Contains(window)))Recheck();
        }
        bool Listen(uint first,uint last,uint thread){
            var hook=SetWinEventHook(first,last,IntPtr.Zero,notification,0,thread,0);
            if(hook==IntPtr.Zero)return false;
            hooks.Add(hook);return true;
        }
        // Only listen to moves, hides, destruction and cloaking on the window
        // threads actually covering this desktop. No input hook or polling loop.
        bool ListenForExposure(){
            if(hooks.Count>0){
                if(watching.SetEquals(surface.Covers))return true;
                Unpark();
            }
            if(notification==null)notification=OnWindowEvent;
            if(!Listen(3,3,0))return false; // foreground
            var threads=new HashSet<uint>();
            foreach(var w in surface.Covers){
                uint id=GetWindowThreadProcessId(w,IntPtr.Zero);
                if(id==0)return false;
                watching.Add(w);
                if(threads.Add(id)&&(!Listen(0x8001,0x8003,id)||!Listen(0x800b,0x800b,id)||!Listen(0x8017,0x8017,id)))return false;
            }
            return threads.Count>0;
        }
        void Unpark(){
            if(parked){Application.Idle-=SleepIdle;parked=false;}
            foreach(IntPtr hook in hooks)UnhookWinEvent(hook);
            hooks.Clear();watching.Clear();
        }
        // Keep existing single-instance commands working with the frame timer off.
        // Wait on their original handles and the UI queue in the same thread.
        void SleepIdle(object sender,EventArgs args){
            while(parked&&!timer.Enabled){
                if(exiting||dirty||!sessionLocked&&(reset||save>0||surface==null||!Surface.IsWindow(surface.Handle))){Recheck();return;}
                uint r=MsgWaitForMultipleObjectsEx((uint)handles.Length,handles,uint.MaxValue,0x04ff,4);
                if(r<handles.Length){
                    commands[r].Set(); // the wait consumed this auto-reset event
                    Recheck();return;
                }
                if(r==uint.MaxValue){Unpark();timer.Interval=600;timer.Start();return;}
                PendingMessage message;
                if(PeekMessage(out message,IntPtr.Zero,0,0,0))return;
            }
        }
        void Park(){
            if(!timer.Enabled||parked)return;
            if(commands==null){
                commands=Array.FindAll(new[]{stop,show,showTrails,showDesk,showBackground,showCounts,showLab,
                    showRebirth,showDisruption,showTour,showSky},e=>e!=null);
                handles=Array.ConvertAll(commands,e=>e.SafeWaitHandle.DangerousGetHandle());
            }
            // Subscribe before the final check, so a window moved during GPU
            // teardown cannot leave a visible desktop asleep.
            if(!sessionLocked){
                if(!ListenForExposure()){Unpark();timer.Interval=600;return;}
                if(!surface.Covered(Screen.PrimaryScreen.WorkingArea)||!watching.IsSupersetOf(surface.Covers)){
                    Unpark();check=0;timer.Interval=16;return;
                }
            }
            timer.Stop();parked=true;
            Application.Idle+=SleepIdle;
        }
        void Rest(double now){
            last=now;
            bool release=sessionLocked||o.ReleaseCovered;
            if(!sessionLocked&&dirty&&desk!=null&&desk.Visible&&desk.WindowState!=FormWindowState.Minimized){
                // An explicit controls edit gets one frozen image, never a new step.
                desk.UpdatePicture(surface.PreviewFrame(DateTime.Now));
                releaseAt=now+3;
            }else if(!release&&surface.Sleeping){
                // Switching from deep sleep, or unlocking under another window:
                // prepare the frozen frame now, before the desktop is exposed.
                surface.Frame(DateTime.Now);
            }
            dirty=false;
            if(!sessionLocked&&(save>0||release&&now<releaseAt)){timer.Interval=250;return;}
            if(release&&surface!=null&&!surface.Sleeping){
                bool usedGl=surface.HasGL;
                surface.Sleep();
                GC.Collect();
                // Some WGL drivers keep large pageable allocations after context
                // destruction. Return cold pages to Windows on long pauses only.
                // This does not free committed bytes. Never trim the layered path.
                if(usedGl&&now>=nextGlTrim){
                    nextGlTrim=now+60;
                    using(var process=System.Diagnostics.Process.GetCurrentProcess())
                        if(process.WorkingSet64>100*1024*1024)EmptyWorkingSet(process.Handle);
                }
            }
            Park();
        }
    }
}
