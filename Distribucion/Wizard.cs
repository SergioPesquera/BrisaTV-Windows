// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class Wizard : Form
{
    readonly Color mint=Color.FromArgb(93,232,193),dim=Color.FromArgb(176,193,213);
    readonly Button go=new Button();
    readonly CheckBox auto=new CheckBox();
    readonly ProgressBar bar=new ProgressBar();
    readonly Label state;
    bool running;
    string folder;
    int U(int n){return (int)Math.Round(n*scale);}
    float scale;
    void At(Control c,int x,int y,int w,int h){
        c.SetBounds(U(x),U(y),U(w),U(h));Controls.Add(c);
    }
    Label Line(string text,int y,int h,float size,bool bold,Color color){
        var label=new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
        At(label,30,y,500,h);return label;
    }
    internal Wizard(){
        Text="Instalar Brisa TV";StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.None;
        using(var g=CreateGraphics())scale=g.DpiX/96f;
        ClientSize=new Size(U(560),U(428));BackColor=Color.FromArgb(13,21,31);
        ForeColor=Color.White;Font=new Font("Segoe UI",10);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Line("BRISA TV    /    "+Installer.Build,18,40,12,true,mint);
        Line("Tu televisión en Windows",62,46,22,true,Color.White);
        Line("Versión detectada    ·    "+(Installer.Arch=="arm64"?"ARM64   (Snapdragon)":"x64   (Intel o AMD)"),112,32,11,true,Color.White);
        Line("Solo para tu usuario. Se descargarán unos 100 MB de Microsoft y GitHub para instalar .NET y mpv. No incluye canales ni suscripciones.",152,66,10,false,dim);
        auto.Text="Actualizar desde GitHub al abrir Brisa TV";auto.ForeColor=Color.White;
        auto.Checked=!File.Exists(Path.Combine(Installer.Root,"sin-actualizaciones"));At(auto,30,225,500,32);
        state=Line("Puedes cambiar esta opción más adelante en Ajustes.",261,54,10,false,dim);
        At(bar,30,321,498,8);bar.Visible=false;
        var license=new LinkLabel{Text="Licencias y código fuente",LinkColor=mint,ActiveLinkColor=Color.White,TextAlign=ContentAlignment.MiddleLeft};
        license.LinkClicked+=delegate{Process.Start(new ProcessStartInfo("https://github.com/SergioPesquera/BrisaTV-Windows/blob/main/DEPENDENCIAS.md"){UseShellExecute=true});};
        At(license,30,353,245,48);
        go.FlatStyle=FlatStyle.Flat;go.FlatAppearance.BorderSize=0;go.Cursor=Cursors.Hand;go.Text="Instalar Brisa TV";go.BackColor=mint;go.ForeColor=BackColor;go.Font=new Font("Segoe UI",11,FontStyle.Bold);
        At(go,310,353,218,48);AcceptButton=go;go.Click+=Install;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(running && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        Installer.Progress=delegate(int n,string s){BeginInvoke((Action)delegate{bar.Value=n;state.Text=s+"   ·   "+n+" %";});};
    }
    async void Install(object sender,EventArgs args){
        if(running)return;
        if(folder!=null){
            try{Process.Start(new ProcessStartInfo(Path.Combine(folder,"BrisaTV.exe")){WorkingDirectory=folder,UseShellExecute=false});Close();}
            catch{state.Text="Abre Brisa TV desde el menú Inicio.";}
            return;
        }
        bool check=auto.Checked;
        running=true;go.Enabled=auto.Enabled=false;go.Text="Instalando…";bar.Visible=true;
        try{
            folder=await Task.Run(()=>Installer.Install(false,false,check));
            bar.Value=100;state.Text="Listo. Encontrarás Brisa TV en el menú Inicio.";go.Text="Abrir Brisa TV";
        }catch(Exception e){bar.Visible=false;state.Text=Installer.Explain(e);go.Text="Reintentar";auto.Enabled=true;}
        finally{running=false;go.Enabled=true;}
    }
}
