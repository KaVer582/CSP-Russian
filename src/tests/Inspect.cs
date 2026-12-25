// Read-only smoke test of the release assembly. No install or elevation command is called.
using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
internal static class Inspect {
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
    static void ForceHandles(Control c){
        if(!c.IsHandleCreated){IntPtr handle=c.Handle;}
        foreach(Control sub in c.Controls)ForceHandles(sub);
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Assembly a=Assembly.LoadFile(Path.GetFullPath(args[0]));
            Type d=a.GetType("CspRussian.Detect",true),p=a.GetType("CspRussian.Profile",true),w=a.GetType("CspRussian.Wizard",true);
            if(a.EntryPoint==null||a.EntryPoint.Name!="Main"||a.GetType("CspRussian.Tests")!=null||d.GetField("TestBase",Static)!=null)throw new Exception("Test build leaked");
            var prof=p.GetMethod("Load",Static).Invoke(null,null);
            var f=d.GetMethod("Auto",Static).Invoke(null,new object[]{prof});
            Console.WriteLine("Release scan (read only) "+f.GetType().GetField("Version").GetValue(f)+" / "+f.GetType().GetField("Action").GetValue(f)+" / "+f.GetType().GetField("Detail").GetValue(f));
            using(var form=(Form)Activator.CreateInstance(w,Instance,null,new object[]{prof,null},null)){
                form.CreateControl();
                if(form.Text!="CSP Russian Installer 1.2")throw new Exception("Window title");
                var meta=System.Diagnostics.FileVersionInfo.GetVersionInfo(a.Location);
                if(meta.ProductVersion!="1.2.0"||meta.CompanyName!="KaVer"||meta.FileVersion!="1.2.0.0"||
                   w.GetField("TestNavigate",Instance)!=null)throw new Exception("Release metadata");
                var card=form.Controls.Find("AuthorCard",true);
                if(card.Length!=1||card[0].Controls.Count!=6||card[0].Controls.Find("AuthorPortrait",true).Length!=1)throw new Exception("Release author card");
                using(var stream=a.GetManifestResourceStream("CSP.KaVer"))
                using(var pic=new Bitmap(stream))
                using(var icon=Icon.ExtractAssociatedIcon(a.Location))
                using(var tile=icon.ToBitmap()){
                    var color=tile.GetPixel(2,2);
                    if(pic.Width!=640||pic.Height!=640||color.R<215||color.G<200||color.B>80)
                        throw new Exception("KaVer portrait or Windows icon");
                }
                Console.WriteLine("PASS 1.2.0 metadata, KaVer portrait, app icon, author and social links");
                w.GetMethod("Checked",Instance).Invoke(form,new object[]{f});
                if(form.Controls.Find("AuthorCard",true).Length!=0)throw new Exception("Card outside welcome");
                ForceHandles(form);
                using(var b=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
                    b.Save(Path.Combine(args[1],"detect.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            Console.WriteLine("PASS release resource, window, auto detection");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}