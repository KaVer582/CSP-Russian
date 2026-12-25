using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CspRussian {
internal partial class Wizard {
    const string AuthorUrl="https://github.com/KaVer582";
    const string RepositoryUrl="https://github.com/KaVer582/CSP-Russian";
    const string ChannelUrl="https://t.me/kaverpyknyl";
    const string VideoUrl="https://www.tiktok.com/@kaver528?_r=1&_t=ZS-9CWDYZtAJGf";
#if TEST
    internal Action<string> TestNavigate;
#endif

    sealed class CreditPanel : Panel {
        readonly ToolTip hint=new ToolTip{InitialDelay=380,ReshowDelay=100};
        public CreditPanel(){DoubleBuffered=true;BackColor=Color.White;}
        public void Hint(Control link,string text){hint.SetToolTip(link,text);}
        protected override void Dispose(bool disposing){
            if(disposing)hint.Dispose();
            base.Dispose(disposing);
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            var g=e.Graphics;
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            float scale=Width/520f;
            g.ScaleTransform(scale,scale);
            using(var path=Mark.Curve(new RectangleF(.6f,.6f,518.8f,102.8f),13))
            using(var fill=new SolidBrush(Color.FromArgb(239,248,247)))
            using(var stroke=new Pen(Color.FromArgb(209,231,228),1)){
                g.FillPath(fill,path);g.DrawPath(stroke,path);
            }
            g.Restore(state);
        }
    }

    internal sealed class PortraitButton : Button {
        readonly Bitmap photo=Mark.Portrait();
        public PortraitButton(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
            BackColor=Color.FromArgb(239,248,247);DoubleBuffered=true;Cursor=Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool over=ClientRectangle.Contains(PointToClient(Cursor.Position));
            var bounds=new Rectangle(2,2,Width-4,Height-4);
            using(var path=Mark.Curve(bounds,Width*.21f)){
                var state=g.Save();
                g.SetClip(path);
                Mark.DrawPortrait(g,photo,bounds);
                g.Restore(state);
                using(var pen=new Pen(over||Focused?Mark.Jade:BackColor,over||Focused?2.5f:1.6f))
                    g.DrawPath(pen,path);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing)photo.Dispose();
            base.Dispose(disposing);
        }
#if TEST
        public void SimulateClick(){OnClick(EventArgs.Empty);}
#endif
    }

    internal sealed class CreditLink : LinkLabel {
#if TEST
        public void SimulateClick(){OnLinkClicked(new LinkLabelLinkClickedEventArgs(Links[0]));}
#endif
    }

    void AddLink(CreditPanel panel,string id,string title,string url,int x,int y,int width){
        var link=new CreditLink{
            Name=id,Text=title+" ↗",AccessibleName=title,AccessibleDescription=url,
            AccessibleRole=AccessibleRole.Link,TabStop=true,TabIndex=panel.Controls.Count,
            Font=F(14,true),TextAlign=ContentAlignment.MiddleLeft,AutoSize=false,
            Bounds=R(x,y,width,32),Cursor=Cursors.Hand,UseMnemonic=false,
            BackColor=Color.Transparent,UseCompatibleTextRendering=false,
            LinkBehavior=LinkBehavior.HoverUnderline,LinkColor=Mark.Jade,
            ActiveLinkColor=Mark.Navy,VisitedLinkColor=Mark.Jade
        };
        link.Links.Clear();
        link.Links.Add(0,link.Text.Length,url);
        link.LinkClicked+=delegate(object sender,LinkLabelLinkClickedEventArgs e){
            Navigate((string)e.Link.LinkData);
        };
        panel.Controls.Add(link);
        panel.Hint(link,url);
    }

    void AuthorCard(int top){
        var panel=new CreditPanel{Bounds=R(38,top,520,104),Name="AuthorCard",TabIndex=0,AccessibleName="Автор и ссылки"};
        body.Controls.Add(panel);
        var portrait=new PortraitButton{
            Name="AuthorPortrait",Bounds=R(13,16,72,72),TabIndex=0,TabStop=true,
            AccessibleRole=AccessibleRole.Link,AccessibleName="Профиль KaVer на GitHub",AccessibleDescription=AuthorUrl
        };
        portrait.Click+=delegate{Navigate(AuthorUrl);};
        panel.Controls.Add(portrait);
        panel.Hint(portrait,AuthorUrl);
        var title=L(panel,"Автор — KaVer",95,12,228,35,18,true,Mark.Ink);
        title.TextAlign=ContentAlignment.MiddleLeft;
        AddLink(panel,"AuthorProfile","GitHub @KaVer582",AuthorUrl,335,14,174);
        AddLink(panel,"AuthorProject","Проект на GitHub",RepositoryUrl,96,55,155);
        AddLink(panel,"AuthorTelegram","Telegram",ChannelUrl,262,55,109);
        AddLink(panel,"AuthorTikTok","TikTok",VideoUrl,395,55,99);
    }

    void Navigate(string url){
#if TEST
        if(TestNavigate==null)throw new InvalidOperationException("Нет обработчика тестовых переходов.");
        TestNavigate(url);
#else
        // Only a user click on one of the four fixed destinations reaches here.
        try{
            using(var browser=Process.Start(new ProcessStartInfo(url){
                UseShellExecute=true,Verb="open",WorkingDirectory=Environment.SystemDirectory
            })){}
            return;
        }catch(Win32Exception){}catch(InvalidOperationException){}catch(System.Security.SecurityException){}
        if(MessageBox.Show(this,"Браузер не открылся. Скопировать адрес ссылки?"+Environment.NewLine+url,
            "CSP Russian",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes){
            try{Clipboard.SetText(url);}
            catch(System.Runtime.InteropServices.ExternalException){
                MessageBox.Show(this,"Буфер обмена занят. Повторите попытку.","CSP Russian");
            }
        }
#endif
    }
}
}