// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Win32;

static class Installer
{
    internal static readonly string Build = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
    internal static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","BrisaTV.Windows");
    internal static string StartLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Brisa TV (Windows).lnk");
    internal const string RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BrisaTV.Windows";
    const string Product="Brisa TV";
    const string Runtime="10.0.16";
    const string Setup="Instalar-BrisaTV.exe";
    const string Site="https://github.com/SergioPesquera/BrisaTV-Windows";
    internal static string Arch;
    static bool rehearsal;
    internal static Action<int,string> Progress=delegate{};
    [DllImport("kernel32.dll")] static extern bool IsWow64Process2(IntPtr proc,out ushort processMachine,out ushort nativeMachine);
    static string NativeArch(){
        ushort process,native;
        if(!IsWow64Process2(Process.GetCurrentProcess().Handle,out process,out native))throw new PlatformNotSupportedException();
        if(native==0xaa64)return "arm64";
        if(native==0x8664)return "x64";
        throw new PlatformNotSupportedException();
    }
    static string Digest(string file,bool sha512){
        using(HashAlgorithm hash=sha512?(HashAlgorithm)SHA512.Create():SHA256.Create())
        using(var stream=File.OpenRead(file))return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    static void Download(string url,string file,string expected,int from,int to,string step){
        Progress(from,step);
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="BrisaTV-Setup/"+Build;
        req.Timeout=45000;req.ReadWriteTimeout=45000;
        using(var response=(HttpWebResponse)req.GetResponse()){
            if(response.ResponseUri.Scheme!="https")throw new InvalidDataException();
            using(var src=response.GetResponseStream())
            using(var dst=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                byte[] buffer=new byte[131072]; long n=0; int size,last=from;
                while((size=src.Read(buffer,0,buffer.Length))>0){
                    n+=size;if(n>150*1024*1024)throw new InvalidDataException();
                    dst.Write(buffer,0,size);
                    if(response.ContentLength>0){
                        int val=(int)(from+n*(to-from)/response.ContentLength);
                        if(val>last){Progress(val,step);last=val;}
                    }
                }
            }
        }
        if(Digest(file,expected.Length==128)!=expected)throw new InvalidDataException();
        Progress(to,step);
    }
    static void Resource(string name,string file){
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var output=File.Create(file))input.CopyTo(output);
    }
    static int Run(string path,string args,string cwd,int seconds){
        var info=new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cwd};
        using(var proc=Process.Start(info)){
            if(!proc.WaitForExit(seconds*1000)){proc.Kill();throw new TimeoutException();}
            return proc.ExitCode;
        }
    }
    static void Prepare(string work,string folder){
        bool arm=Arch=="arm64";
        string suffix="-"+Runtime+"-win-"+Arch+".zip";
        string net=Path.Combine(work,"core.zip"),desk=Path.Combine(work,"desktop.zip"),mpv=Path.Combine(work,"mpv.7z");
        Download("https://builds.dotnet.microsoft.com/dotnet/Runtime/"+Runtime+"/dotnet-runtime"+suffix,net,
            arm?"e72917884cf40bc236d201797916dda0d0f40a1f753163affaecd9b022f115f27bf37fa1e2d44a294370ff27c4233c1c8ef669c5ccf1ef781ef5b498cbf04caf":
            "49d59abed15d08c1369a9b8b4441dc472ef95a915d38c0c1090d0b2d6b5fa9e430cf4e6a410629afeab54dac4b3b0d102ebcdc07ae3930f5954dcf8fe0c30858",2,30,"Descargando .NET de Microsoft");
        Download("https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/"+Runtime+"/windowsdesktop-runtime"+suffix,desk,
            arm?"c0981b394dc9390499932ec693f663fa0862455f6d0c0ef4674e1d2343a5ba0910cd51a69cceb49777b30aad31ff841b79f25e8cf51643cc100ad6ad12dad67e":
            "081637c3a6da892d79d44b7590bbfb5d773788999b91b56dc3a944bc292f5c52a158861b3d71f685037702604aec89e48b2d938407d44b582eb80513de361a76",31,59,"Descargando Windows Desktop");
        Download("https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261210/mpv-dev-"+(arm?"aarch64":"x86_64")+"-20261210-git-afd386480c.7z",mpv,
            arm?"2d6c2be4386b90a7f93340df0382272b16769849e1002a055a85dbc7a31786d9":
            "9f7cb0c52e4e1297aa5ab2e33fe59273b81646a8d93b9361042d8d4c875d3af5",60,84,"Descargando el motor mpv");
        Progress(85,"Preparando Brisa TV");
        var payload=Path.Combine(work,"app.zip");
        Resource(Arch+".zip",payload);
        ZipFile.ExtractToDirectory(payload,folder);
        var runtime=Path.Combine(folder,"runtime");
        ZipFile.ExtractToDirectory(net,runtime);ZipFile.ExtractToDirectory(desk,runtime);
        string tar=Path.Combine(Environment.SystemDirectory,"tar.exe");
        if(Run(tar,"-xf \""+mpv+"\" libmpv-2.dll",folder,80)!=0)throw new InvalidDataException();
        if(Digest(Path.Combine(folder,"libmpv-2.dll"),false)!=(arm?"afb339384ce58c636581c82e01b8d67418e3091a1ba828027bf1a7b32948227b":
            "0cdea144d82472c0fa7b74e6184d30cbea123d2bcad9f4f8dec9bded4fccb62a"))throw new InvalidDataException();
        var legal=Path.Combine(folder,"Licencias");Directory.CreateDirectory(legal);
        Resource("fuentes.zip",Path.Combine(legal,"Fuentes-BrisaTV.zip"));
        foreach(var f in new[]{"LICENSE","DEPENDENCIAS.md","mpv-LICENSE.GPL.txt","mpv-LICENSE.LGPL.txt","mpv-Copyright.txt"})
            Resource(f,Path.Combine(legal,f));
        File.Copy(Application.ExecutablePath,Path.Combine(folder,Setup));
        Progress(95,"Verificando la reproducción de vídeo");
        if(Run(Path.Combine(folder,"BrisaTV.exe"),"--comprobar",folder,30)!=0)throw new InvalidOperationException("La prueba de vídeo falló. Comprueba Direct3D 11 y el controlador gráfico.");
    }
    static void Link(string path,string folder){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        link.TargetPath=Path.Combine(folder,"BrisaTV.exe");link.WorkingDirectory=folder;
        link.Description="Brisa TV "+Build;link.IconLocation=Path.Combine(folder,"BrisaTV.exe")+",0";link.Save();
    }
    static Version Installed(){
        if(rehearsal)return Version.Parse(File.ReadAllText(Path.Combine(Root,"test-version.txt")));
        using(var key=Registry.CurrentUser.OpenSubKey(RegistryPath)){
            Version v;
            return key!=null && Version.TryParse((string)key.GetValue("DisplayVersion"),out v)?v:new Version(0,0,0);
        }
    }
    static void Register(string folder){
        Link(StartLink,folder);
        if(rehearsal){ File.WriteAllText(Path.Combine(Root,"test-version.txt"),Build);return; }
        using(var key=Registry.CurrentUser.CreateSubKey(RegistryPath)){
            key.SetValue("DisplayName","Brisa TV (Windows)");
            key.SetValue("DisplayVersion",Build);
            key.SetValue("InstallLocation",folder);
            key.SetValue("DisplayIcon",Path.Combine(folder,"BrisaTV.exe"));
            key.SetValue("URLInfoAbout",Site);
            key.SetValue("NoModify",1);key.SetValue("NoRepair",1);
            key.SetValue("UninstallString","\""+Path.Combine(folder,Setup)+"\" --desinstalar");
        }
    }
    // Track only files supplied by this installer. Leave user additions in place.
    static void Inventory(string folder){
        var files=Directory.GetFiles(folder,"*",SearchOption.AllDirectories);
        using(var writer=new StreamWriter(Path.Combine(folder,"Brisa.installed"))){
            foreach(var path in files)writer.WriteLine(path.Substring(folder.Length+1));
        }
    }
    static void RemoveVersion(string folder){
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        var inventory=Path.Combine(folder,"Brisa.installed");
        if(!File.Exists(inventory))return;
        var dirs=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var file in File.ReadAllLines(inventory)){
            if(file.Length==0 || Path.IsPathRooted(file) || file.Contains(":") || file.Contains(".."))throw new InvalidDataException();
            var path=Path.GetFullPath(Path.Combine(folder,file));
            if(!path.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            for(var parent=Path.GetDirectoryName(path);parent!=folder;parent=Path.GetDirectoryName(parent)){
                if(!Directory.Exists(parent))continue;
                if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                dirs.Add(parent);
            }
            if(File.Exists(path))File.Delete(path);
        }
        File.Delete(inventory);
        var ordered=new System.Collections.Generic.List<string>(dirs);
        ordered.Sort((a,b)=>b.Length.CompareTo(a.Length));
        ordered.Add(folder);
        foreach(var path in ordered)if(Directory.Exists(path)&&Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path);
    }
    static void Clean(string dir){
        if(!Directory.Exists(dir))return;
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        foreach(var sub in Directory.GetDirectories(dir))Clean(sub);
        foreach(var f in Directory.GetFiles(dir))File.Delete(f);
        Directory.Delete(dir);
    }
    internal static string Install(bool update,bool test,bool auto){
        using(var mutex=new Mutex(false,@"Local\BrisaTV.Windows.Setup")){
            try{if(!mutex.WaitOne(0))throw new InvalidOperationException("Ya hay otra instalación en curso.");}
            catch(AbandonedMutexException){}
            try{
                var version=Version.Parse(Build);
                var target=Path.Combine(Root,Build);
                if(!test && version<Installed())throw new InvalidOperationException("Ya hay una versión más reciente.");
                if(update && (Installed().Major==0 || version<=Installed()))return target;
                if(!test && File.Exists(Path.Combine(target,"BrisaTV.exe")) && File.Exists(Path.Combine(target,"libmpv-2.dll"))){
                    Register(target);if(!update)SetAuto(auto);return target;
                }
                var work=Path.Combine(test?Path.GetTempPath():Root,"Brisa-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                try{
                    var folder=Path.Combine(work,"programa");
                    Prepare(work,folder);
                    if(test){Link(Path.Combine(work,"Prueba.lnk"),folder);return folder;}
                    Inventory(folder);
                    Directory.Move(folder,target);
                    Register(target);
                    if(!update)SetAuto(auto);
                    Progress(100,"Instalación completada");
                    return target;
                }finally{try{Clean(work);}catch{}}
            }finally{mutex.ReleaseMutex();}
        }
    }
    static void SetAuto(bool enabled){
        string path=Path.Combine(Root,"sin-actualizaciones");
        if(enabled)File.Delete(path);else File.WriteAllText(path,"");
    }
    static int Uninstall(){

        var temp=Path.Combine(Path.GetTempPath(),"Brisa-Quitar-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(Application.ExecutablePath,temp);
        Process.Start(new ProcessStartInfo(temp,"--quitar-confirmado"){UseShellExecute=false});
        return 0;
    }
    static void RemoveInstalled(){
        if(!rehearsal)Thread.Sleep(1200);
        if(!Directory.Exists(Root) || (File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)return;
        if(!rehearsal)foreach(var active in Process.GetProcessesByName("BrisaTV")){
            if(active.MainModule.FileName.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Cierra Brisa TV antes de desinstalar.");
        }
        foreach(var dir in Directory.GetDirectories(Root)){
            Version v;
            if(Version.TryParse(Path.GetFileName(dir),out v) && File.Exists(Path.Combine(dir,Setup)) && File.Exists(Path.Combine(dir,"BrisaTV.exe")))RemoveVersion(dir);
        }
        File.Delete(StartLink);
        if(!rehearsal)Registry.CurrentUser.DeleteSubKeyTree(RegistryPath,false);
        File.Delete(Path.Combine(Root,"ultima-consulta.txt"));File.Delete(Path.Combine(Root,"sin-actualizaciones"));
        string pending=Path.Combine(Root,"pendiente");
        if(Directory.Exists(pending) && Directory.GetFileSystemEntries(pending).Length==0)Directory.Delete(pending);
        if(Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
    }
    // Exercise staging, version checks, shortcut handoff and removal in an isolated folder.
    static int Rehearse(){
        rehearsal=true;
        Root=Path.Combine(Path.GetTempPath(),"Brisa-Ensayo-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        StartLink=Path.Combine(Root,"Prueba.lnk");
        try{
            File.WriteAllText(Path.Combine(Root,"test-version.txt"),"1.0.0");
            var previous=Path.Combine(Root,"1.0.0");
            Directory.CreateDirectory(previous);
            File.WriteAllText(Path.Combine(previous,Setup),"test");
            File.WriteAllText(Path.Combine(previous,"BrisaTV.exe"),"test");
            Inventory(previous);
            SetAuto(false);
            string folder=Install(true,false,false);
            if(!File.Exists(StartLink) || !Directory.Exists(previous) || !File.Exists(Path.Combine(Root,"sin-actualizaciones")) ||
                Installed().ToString()!=Build || !File.Exists(Path.Combine(folder,"Licencias","Fuentes-BrisaTV.zip")))return 21;
            if(Install(true,false,false)!=folder)return 22;
            File.WriteAllText(Path.Combine(previous,"conservar.txt"),"test");
            RemoveInstalled();
            if(File.Exists(StartLink) || !File.Exists(Path.Combine(previous,"conservar.txt")) || File.Exists(Path.Combine(previous,Setup)) || Directory.Exists(folder))return 23;
            return 0;
        }finally{if(Directory.Exists(Root))Clean(Root);}
    }
    [STAThread] static int Main(string[] args){
        bool silent=args.Length>0 && (args[0]=="--actualizar" || args[0].StartsWith("--probar"));
        try{
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            Arch=NativeArch();
            if(args.Length==1){
                if(args[0]=="--probar-ciclo")return Rehearse();
                if(args[0]=="--desinstalar")return Uninstall();
                if(args[0]=="--quitar-confirmado"){
                    if(MessageBox.Show("¿Desinstalar Brisa TV? Se conservarán la lista y los ajustes de tu usuario. Puedes borrarlos antes desde Ajustes.","Brisa TV",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)RemoveInstalled();return 0;
                }
                if(args[0]=="--actualizar"){Install(true,false,true);return 0;}
                if(args[0]=="--probar" || args[0]=="--probar-x64"){
                    if(args[0]=="--probar-x64")Arch="x64";
                    Install(false,true,true);return 0;
                }
                return 1;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Wizard());
            return 0;
        }catch(Exception e){
            if(!silent)MessageBox.Show(Explain(e),Product,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return e is WebException?10:e is InvalidDataException?11:e is InvalidOperationException?12:e is IOException?13:14;
        }
    }
    internal static string Explain(Exception e){
        if(e is InvalidOperationException)return e.Message;
        if(e is PlatformNotSupportedException || e is EntryPointNotFoundException)return "Necesitas Windows de 64 bits, ARM64 o x64.";
        if(e is WebException)return "No se pudo completar la descarga. Comprueba Internet e inténtalo de nuevo.";
        if(e is InvalidDataException)return "Uno de los componentes no superó la verificación. No se instalará.";
        return "Cierra Brisa TV y vuelve a intentarlo. Comprueba el espacio disponible y los permisos de tu usuario.";
    }
}

