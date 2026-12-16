using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;

[assembly:AssemblyTitle("CSP Russian Installer")]
[assembly:AssemblyDescription("Русский интерфейс Clip Studio Paint 5.0.0")]
[assembly:AssemblyCompany("CSP Russian")]
[assembly:AssemblyProduct("CSP Russian Installer")]
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:AssemblyFileVersion("1.1.0.0")]
[assembly:AssemblyInformationalVersion("1.1.0")]
namespace CspRussian {
internal static class Program {
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try{
            var p=Profile.Load();
            string selected=null;
            if(args.Length==2&&args[0]=="--confirm"&&Detect.Admin())selected=args[1];
            using(var w=new Wizard(p,selected))Application.Run(w);
        }catch(Exception e){MessageBox.Show(Detect.Message(e),"CSP Russian Installer",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
internal sealed class Flat : Button {
    public bool Primary;
    public Flat(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;DoubleBuffered=true;}
    protected override void OnPaint(PaintEventArgs a){
        var g=a.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
        bool over=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color bg=Primary?(!Enabled?Color.FromArgb(196,209,211):over?Color.FromArgb(0,93,85):Mark.Jade):over?Color.FromArgb(232,242,242):Parent.BackColor;
        using(var path=Mark.Curve(new RectangleF(1,1,Width-2,Height-2),Height*.19f))
        using(var b=new SolidBrush(bg))using(var p=new Pen(Color.FromArgb(204,214,220),1)){
            g.FillPath(b,path);if(!Primary)g.DrawPath(p,path);
        }
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,Primary?Color.White:Enabled?Mark.Ink:Color.Gray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10),Primary?Color.White:Mark.Ink,bg);
    }
}
internal sealed class Meter : Control {
    int percent;
    public Meter(){
        DoubleBuffered=true;
        AccessibleName="Ход установки";
        AccessibleRole=AccessibleRole.ProgressBar;
    }
    public int Value{set{percent=Math.Max(0,Math.Min(100,value));AccessibleDescription=percent+" %";Invalidate();}}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
        using(var path=Mark.Curve(new RectangleF(0,0,Width-1,Height-1),(Height-1)*.49f))
        using(var track=new SolidBrush(Color.FromArgb(224,235,237)))
        using(var fill=new SolidBrush(Mark.Jade)){
            g.FillPath(track,path);
            var state=g.Save();
            g.SetClip(new Rectangle(0,0,(int)Math.Round(Width*percent/100.0),Height));
            g.FillPath(fill,path);g.Restore(state);
        }
    }
}
internal class Wizard : Form {
    readonly Profile profile;
    readonly float z;
    readonly Panel body,footer;
    internal int page;
    Flat next,back,cancel;
    Meter bar;
    Label operation,figure;
    Finding result;
    bool working,closing;
    internal bool removing;
    Color Muted=Mark.Grey;
    int N(float x){return (int)Math.Round(x*z);}
    Rectangle R(float x,float y,float w,float h){return new Rectangle(N(x),N(y),N(w),N(h));}
    Font F(float n,bool bold){return new Font("Segoe UI",n*z,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    internal Wizard(Profile p,string selected){
        profile=p;Text="CSP Russian Installer";Name="CspRussianWizard";
        FormBorderStyle=FormBorderStyle.FixedSingle;StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;BackColor=Color.White;
        var area=Screen.PrimaryScreen.WorkingArea;
        using(var g=CreateGraphics())z=Math.Min(Math.Max(1f,g.DpiX/96f),Math.Min((area.Width-20)/820f,(area.Height-56)/510f));
        ClientSize=new Size(N(820),N(510));
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        body=new Panel{Bounds=R(224,0,596,432),BackColor=Color.White,TabIndex=0};
        footer=new Panel{Bounds=R(224,432,596,78),BackColor=Color.FromArgb(247,249,250),TabIndex=1};
        Controls.Add(body);Controls.Add(footer);
        footer.Paint+=delegate(object x,PaintEventArgs e){using(var pen=new Pen(Color.FromArgb(227,234,236)))e.Graphics.DrawLine(pen,0,0,footer.Width,0);};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(working&&page==4&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;return;}
            closing=true;
        };
        if(selected==null)Welcome();
        else Shown+=delegate{Scan(selected,true);};
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(Mark.Navy))g.FillRectangle(b,R(0,0,224,510));
        Mark.Paint(g,N(23),N(31),N(43),false);
        Draw(g,"CSP Russian",76,34,144,31,20,true,Color.White);
        Draw(g,"CLIP STUDIO PAINT   5.0.0",23,85,195,22,12,true,Color.FromArgb(167,196,211));
        string[] labels={"Начало","Проверка","Подтверждение",removing?"Восстановление":"Установка","Завершение"};
        for(int i=0;i<5;i++){
            int y=146+i*54;
            if(i!=4)using(var pen=new Pen(i+1<page?Mark.Mint:Color.FromArgb(64,91,108),N(2)))g.DrawLine(pen,N(39),N(y+30),N(39),N(y+53));
            var rect=R(24,y,30,30);bool past=i+1<page,here=i+1==page;
            using(var b=new SolidBrush(here?Mark.Mint:past?Color.FromArgb(32,82,85):Color.FromArgb(44,68,85)))g.FillEllipse(b,rect);
            if(past)using(var pen=new Pen(Mark.Mint,2*z)){
                g.DrawLines(pen,new[]{new Point(N(32),N(y+15)),new Point(N(37),N(y+20)),new Point(N(46),N(y+10))});
            } else using(var f=F(14,true))TextRenderer.DrawText(g,(i+1).ToString(),f,rect,here?Mark.Navy:Color.FromArgb(205,220,230),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            Draw(g,labels[i],65,y,157,30,15,here,here?Color.White:Color.FromArgb(195,215,226));
        }
        using(var p=new Pen(Color.FromArgb(56,83,98)))g.DrawLine(p,N(24),N(439),N(199),N(439));
        Draw(g,"Перевод "+profile.Release,23,452,190,25,14,true,Color.White);
        Draw(g,"Независимый проект",23,475,190,21,12,false,Color.FromArgb(183,205,216));
    }
    void Draw(Graphics g,string t,int x,int y,int w,int h,int size,bool b,Color color){
        using(var f=F(size,b))TextRenderer.DrawText(g,t,f,R(x,y,w,h),color,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
    }
    Label L(Control parent,string text,int x,int y,int w,int h,int size,bool bold,Color color) {
        var label=new Label{Bounds=R(x,y,w,h),Font=F(size,bold),Text=text,UseMnemonic=false,ForeColor=color,AutoSize=false,BackColor=Color.Transparent,TextAlign=ContentAlignment.TopLeft};
        parent.Controls.Add(label);return label;
    }
    Label Txt(string text,int y,int h,int size,bool b,Color c){return L(body,text,36,y,524,h,size,b,c);}
    Flat Btn(Control par,string name,int x,int y,int w,int h,bool primary,Action handler){
        Flat b=new Flat{Bounds=R(x,y,w,h),Text=name,Font=F(15,primary),Primary=primary,TabIndex=par.Controls.Count};
        b.Click+=delegate{handler();};par.Controls.Add(b);return b;
    }
    void ClearPanel(Panel view){while(view.Controls.Count>0)view.Controls[0].Dispose();}
    void Page(int current,string title){
        AcceptButton=null;CancelButton=null;ClearPanel(body);ClearPanel(footer);
        page=current;working=false;back=next=cancel=null;
        Txt("ШАГ "+page+" ИЗ 5",30,20,13,true,Mark.Jade);
        Txt(title,57,51,title.Length>26?26:30,true,Mark.Ink);
        Invalidate();
    }
    void Nav(string action,Action go,Action prev,bool quit){
        if(prev!=null)back=Btn(footer,"Назад",36,17,100,44,false,prev);
        int width=action!=null&&action.Length>12?198:148;
        if(quit){cancel=Btn(footer,"Отмена",action==null?450:560-width-121,17,110,44,false,Close);CancelButton=cancel;}
        if(action!=null){next=Btn(footer,action,560-width,17,width,44,true,go);AcceptButton=next;next.Select();}
    }
    Panel Box(int y,int h,Color c){
        var box=new Panel{Bounds=R(38,y,520,h),BackColor=c};body.Controls.Add(box);return box;
    }
    void Notice(string text,int y,int height,bool warning){
        Panel box=Box(y,height,warning?Color.FromArgb(255,244,227):Color.FromArgb(233,247,244));
        Color c=warning?Color.FromArgb(130,72,16):Color.FromArgb(6,87,78);
        box.Controls.Add(new Panel{BackColor=warning?Color.FromArgb(226,144,58):Mark.Jade,Bounds=R(0,0,4,height)});
        var l=L(box,text,16,5,489,height-10,14,false,c);l.TextAlign=ContentAlignment.MiddleLeft;
    }
    internal void Welcome(){
        removing=false;Page(1,"CSP Russian");
        Txt("Добро пожаловать в установщик русской локализации Clip Studio Paint!",117,69,21,true,Mark.Ink);
        Txt("Этот установщик поможет перевести интерфейс вашей программы на русский язык.",198,66,17,false,Muted);
        Notice("Мастер сам найдёт программу и сохранит исходные файлы. Чтобы вернуть английский язык, снова откройте этот установщик.",276,78,false);
        Txt("CSP Russian — независимый пользовательский проект. Он не связан с CELSYS.",372,51,14,false,Muted);
        Nav("Далее",delegate{Scan(null,false);},null,true);
    }
    void Scan(string folder,bool confirm) {
        removing=false;Page(2,"Проверка программы");
        Txt("Ищем Clip Studio Paint и проверяем версию и языковые ресурсы…",125,66,17,false,Muted);
        body.Controls.Add(new ProgressBar{Bounds=R(38,210,520,8),Style=ProgressBarStyle.Marquee});
        working=true;Nav(null,null,null,true);
        var worker=new BackgroundWorker();
        worker.DoWork+=delegate(object sender,DoWorkEventArgs e){e.Result=folder==null?Detect.Auto(profile):Detect.Scan(folder,profile);};
        worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            worker.Dispose();if(closing||IsDisposed)return;
            result=e.Error==null?(Finding)e.Result:new Finding{Folder=folder,Version="—",Detail=Detect.Message(e.Error)};
            if(confirm&&result.CanChange)Confirm();else Checked(result);
        };
        worker.RunWorkerAsync();
    }
    void Details(){
        Txt("Версия программы",114,28,15,false,Muted);
        L(body,result.Version=="5.0.0.0"?"5.0.0":result.Version,219,113,340,29,16,true,Mark.Ink);
        Txt("Папка Clip Studio Paint",151,25,14,false,Muted);
        var field=new TextBox{ReadOnly=true,Multiline=true,TabStop=false,WordWrap=true,ScrollBars=ScrollBars.Vertical,
            Bounds=R(38,177,520,55),Text=string.IsNullOrEmpty(result.Folder)?"Папка не найдена":result.Folder,Font=F(14,false),ForeColor=Mark.Ink,BackColor=Color.FromArgb(247,249,251),BorderStyle=BorderStyle.FixedSingle};
        body.Controls.Add(field);field.Select(0,0);
    }
    internal void Checked(Finding found){
        result=found;removing=result.Action==Mode.Remove||result.Action==Mode.Recover;Page(2,"Проверка программы");Details();
        Notice(result.Detail,247,94,!result.CanChange&&result.Action!=Mode.Legacy);
        Btn(body,"Выбрать папку…",38,357,172,40,false,Browse);
        Btn(body,"Повторить поиск",222,357,178,40,false,delegate{Scan(null,false);});
        if(result.CanChange) Nav("Далее",Elevate,Welcome,true);
        else Nav("Закрыть",Close,Welcome,false);
    }
    void Browse(){
        using(var pick=new FolderBrowserDialog()){
            pick.Description="Укажите папку Clip Studio Paint, в которой находится CLIPStudioPaint.exe.";
            pick.ShowNewFolderButton=false;
            if(pick.ShowDialog(this)==DialogResult.OK)Scan(Detect.FromFolder(pick.SelectedPath),false);
        }
    }
    void Elevate(){
        if(Detect.Admin()){Confirm();return;}
        try{
            var pi=new ProcessStartInfo(Application.ExecutablePath,"--confirm \""+result.Folder+"\""){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
            using(var child=Process.Start(pi)){if(child!=null)Close();}
        }catch(Win32Exception w){
            MessageBox.Show(this,w.NativeErrorCode==1223?"Запрос Windows отменён. Ничего не изменилось.":"Для записи языковых файлов нужны права администратора Windows. Ничего не изменилось.","CSP Russian",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
    internal void Confirm(){
        removing=result.Action==Mode.Remove||result.Action==Mode.Recover;
        Page(3,removing?"Вернуть английский язык?":"Установить русский язык?");
        Details();
        Notice("Сохраните рисунки и закройте CLIP STUDIO PAINT и CLIP STUDIO. Оставьте их закрытыми до конца работы мастера.",246,72,true);
        Txt(removing?"Мастер вернёт оригинальные языковые файлы и удалит проверенные копии. Настройки и рисунки сохранятся.":
            "Мастер сохранит оригиналы и заменит только английские языковые файлы. Настройки, рисунки и материалы сохранятся.",334,86,15,false,Muted);
        Nav(removing?"Восстановить":"Установить",BeginWork,delegate{Checked(result);},true);
    }
    internal void Progress(){
        Page(4,removing?"Восстановление":"Установка перевода");
        working=true;
        Txt("Не запускайте Clip Studio Paint, пока мастер проверяет и сохраняет файлы.",128,75,17,false,Muted);
        operation=L(body,"Подготовка",38,225,437,29,15,true,Mark.Ink);
        figure=L(body,"0 %",478,225,80,29,15,true,Mark.Jade);
        figure.TextAlign=ContentAlignment.TopRight;
        bar=new Meter{Bounds=R(38,264,520,12)};
        body.Controls.Add(bar);
        Notice("После записи мастер проверит все языковые ресурсы. Дождитесь сообщения о результате.",316,73,false);
        Nav(null,null,null,false);
    }
    internal void UpdateBar(int n,string label){bar.Value=n;operation.Text=label;figure.Text=n+" %";}
    void BeginWork(){
        Progress();
        var worker=new BackgroundWorker{WorkerReportsProgress=true};
        worker.DoWork+=delegate(object sender,DoWorkEventArgs e){
            e.Result=Store.Apply(result,profile,(n,text)=>worker.ReportProgress(n,text));
        };
        worker.ProgressChanged+=delegate(object sender,ProgressChangedEventArgs e){
            if(!closing&&page==4)UpdateBar(e.ProgressPercentage,(string)e.UserState);
        };
        worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            worker.Dispose();
            if(closing||IsDisposed)return;
            if(e.Error!=null)Failure(Detect.Message(e.Error));else Complete((string)e.Result);
        };
        worker.RunWorkerAsync();
    }
    internal void Failure(string detail){
        Page(4,"Операция остановлена");
        Notice(detail,121,174,true);
        Txt("Устраните причину и повторите проверку. Мастер заново проверит программу и резервные копии.",317,95,16,false,Muted);
        Nav("Проверить снова",delegate{Scan(result.Folder,false);},null,true);
    }
    internal void Complete(string note){
        Page(5,"Готово");
        Txt(removing?"Английский интерфейс Clip Studio Paint восстановлен!":"Русская локализация Clip Studio Paint успешно установлена!",123,72,21,true,Mark.Ink);
        Txt(removing?"Русификатор удалён. Теперь можно запустить Clip Studio Paint.":"Теперь вы можете пользоваться программой на русском языке.",209,68,17,false,Muted);
        bool hasNote=!string.IsNullOrEmpty(note);
        Notice(hasNote?note:removing?"Оригинальные файлы проверены. Рисунки, настройки и материалы сохранены.":"Оставьте установщик у себя. Чтобы вернуть английский интерфейс, закройте Paint и снова запустите этот файл.",288,90,hasNote);
        Nav("Завершить",Close,null,false);
    }
}
}
