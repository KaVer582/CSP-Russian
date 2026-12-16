// Launch the exact managed entry point on an STA and exercise the read-only welcome and scan only.
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
internal static class Startup {
    static bool booted,scanned;
    static Type wt;
    static int last=-1;
    static void Check(object sender,EventArgs e){
        try{
            var f=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.GetType()==wt);
            if(f==null){return;}
            var opt=BindingFlags.NonPublic|BindingFlags.Instance;
            var page=(int)wt.GetField("page",opt).GetValue(f);
            if(page!=last){Console.WriteLine("Page "+page+" visible "+f.Visible);last=page;}
            if(page==1&&!booted&&f.AcceptButton!=null&&((Control)f.AcceptButton).Text=="Далее"){
                booted=true;
                f.AcceptButton.PerformClick();
                return;
            }
            if(page==2&&booted&&wt.GetField("result",opt).GetValue(f)!=null&&f.AcceptButton!=null){
                scanned=true;
                Application.Idle-=Check;
                Console.WriteLine("Scan complete");
                f.Close();
            }
        }catch(Exception err){Console.WriteLine(err);Environment.Exit(3);}
    }
    [STAThread] static int Main(string[] args){
        try {
            var a=Assembly.LoadFile(Path.GetFullPath(args[0]));
            wt=a.GetType("CspRussian.Wizard",true);
            Console.WriteLine("Testing "+a.GetName().Name);
            System.Threading.Tasks.Task.Factory.StartNew(delegate{
                Thread.Sleep(18000);
                Console.WriteLine("Read-only test timed out; stage "+last);Environment.Exit(2);
            });
            Application.ThreadException+=delegate(object x,ThreadExceptionEventArgs err){Console.WriteLine(err.Exception);Environment.Exit(4);};
            Application.Idle+=Check;
            a.EntryPoint.Invoke(null,new object[]{new string[0]});
            if(!booted||!scanned)throw new Exception("Startup or scan failed");
            Console.WriteLine("PASS release Main, welcome, Next, asynchronous read-only scan, close");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
