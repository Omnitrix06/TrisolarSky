using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Trisolar;
class EditorCheck {
    static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Shot(Form f,string path){
        using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
            using(var g=Graphics.FromImage(b))g.Clear(f.BackColor);
            foreach(Control c in f.Controls)if(c.Visible)c.DrawToBitmap(b,c.Bounds);
            b.Save("work/"+path+".png",ImageFormat.Png);
        }
    }
    static Button Find(Form f,string text){return f.Controls.OfType<Button>().First(x=>x.Text==text);}
    [STAThread] static void Main(){
        Surface.SetProcessDPIAware();Application.EnableVisualStyles();
        var o=new Options{Mode=0,MassModel=1,EvolutionMode=Evolution.Novel};
        var live=new Universe(0,1,0,1,o);var text=Elements.Format(live.F);
        for(int i=0;i<3;i++){
            var d=new SeedSpace(text){Plane=i};
            var v=d.Vector(3);var p=d.Project(v);
            d.Move(.2,-.35);var moved=d.Vector(3);var q=d.Project(moved);
            Assert(Math.Abs(q.X-p.X-.2)<1e-10&&Math.Abs(q.Y-p.Y+.35)<1e-10,"drag projection");
            Assert(i==0?moved.Z==v.Z:i==1?moved.Y==v.Y:moved.X==v.X,"normal coordinate");
            Assert(Elements.Read(d.Text(),new Flight()),"valid edit");
        }
        var sample=SeedSpace.Exchange();
        var tr=new OrbitTrial(sample,o);
        while(!tr.Done)tr.Step();
        Console.WriteLine("Trial: {0} yr, first transfer {1}, {2} points",tr.Run.Years,tr.Transfer,tr.Count);
        Assert(tr.Transfer.StartsWith("γ → α")&&tr.Run.Transfers>0&&tr.Run.Years>=12,"capture");
        Assert(live.Time==0&&live.Counts.SystemNumber==1&&!o.Custom,"preview isolated");
        var x=new SeedSpace(text);Array.Copy(x.Row,1,x.Row,22,3);
        Assert(!Elements.Read(x.Text(),new Flight()),"overlap");
        using(var f=new OrbitEditor(text,o){ShowInTaskbar=false,Opacity=0}){
            f.Show();Application.DoEvents();
            Shot(f,"edit");
            var canvas=f.Controls.Cast<Control>().First(c=>c.GetType().Name=="View");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var draft=(SeedSpace)typeof(OrbitEditor).GetField("draft",flags).GetValue(f);
            var a=draft.Vector(3);var b=draft.Project(a);
            int x0=(int)(canvas.Width/2+b.X*canvas.Height*.5/draft.Span),y0=(int)(canvas.Height/2+b.Y*canvas.Height*.5/draft.Span);
            foreach(string action in new[]{"OnMouseDown","OnMouseMove","OnMouseUp"}){
                int dx=action=="OnMouseDown"?0:15;
                canvas.GetType().GetMethod(action,flags).Invoke(canvas,new object[]{new MouseEventArgs(MouseButtons.Left,1,x0+dx,y0,0)});
            }
            Assert((draft.Vector(3)-a).Length>.01&&draft.Vector(3).Z==a.Z,"runtime drag");
            Find(f,"主星更替示例").PerformClick();Find(f,"试算 12 年").PerformClick();
            var tick=typeof(OrbitEditor).GetMethod("AdvancePreview",BindingFlags.NonPublic|BindingFlags.Instance);
            for(int i=0;i<120;i++)tick.Invoke(f,null);
            Shot(f,"trial");
            var edits=f.Controls.OfType<TextBox>().ToArray();
            edits[0].Text="0";Assert(!Find(f,"填回实验室").Enabled,"reject bad mass");
            edits[0].Text="1";edits[6].Text="19.25";
            Find(f,"填回实验室").PerformClick();
            Assert(f.Result!=null&&Elements.Read(f.Result,new Flight())&&new SeedSpace(f.Result).Row[27]==19.25,"commit draft");
        }
        Console.WriteLine("PASS orbit editor, camera, trial and validation");
    }
}
