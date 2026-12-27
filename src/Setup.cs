using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyProduct("GPD Win Mini 2025 Keyboard Backlight Mod")]
[assembly: AssemblyTitle("MiniGlow Setup")]
[assembly: AssemblyCompany("Dencho")]
[assembly: AssemblyDescription("Made by Dencho")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

static class Setup {
    const string Name = "MiniGlow2025";
    const string Product = "GPD Win Mini 2025 Keyboard Backlight Mod";
    const string Root = @"C:\Program Files\MiniGlow2025";
    const string Binary = Root + @"\MiniGlowService.exe";
    const string Module = Root + @"\LpcIO.bin";
    const string Driver = @"C:\Program Files\PawnIO\PawnIOLib.dll";
    const string ModuleUrl = "https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/c1b6a530f7f29ed8a9028639184ef9ddc02e038f/LibreHardwareMonitorLib/Resources/PawnIo/LpcIO.bin";
    const string ModuleHash = "B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E";
    const string DriverUrl = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
    const string DriverHash = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
    const string ServiceKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\" + Name;
    const int Width = 64;
    const ConsoleColor Cyan = ConsoleColor.Cyan, Dim = ConsoleColor.DarkCyan;
    static void Ink(string s, ConsoleColor c) {
        if(!Console.IsOutputRedirected) Console.ForegroundColor=c;
        Console.Write(s);
    }
    static void Rule(char ch) {
        Ink("  +"+new string(ch,Width)+"+\n",Cyan);
    }
    static void Line(string s="", ConsoleColor c=ConsoleColor.Gray, bool center=false) {
        string value = center ? new string(' ',Math.Max(0,(Width-s.Length)/2))+s : "  "+s;
        Ink("  |",Dim); Ink(value.PadRight(Width),c); Ink("|\n",Dim);
    }
    static void Header() {
        if(!Console.IsOutputRedirected) {Console.Title=Product; Console.Clear();}
        Rule('-');
        Line(Product,Cyan,true);
        Line("Made by Dencho  /  v1.1.0",ConsoleColor.Gray,true);
        Rule('-');
    }
    static string State(string id) {
        using(var sc=new ServiceController(id)){
            try {return sc.Status.ToString();}
            catch(InvalidOperationException e){
                var cause=e.InnerException as Win32Exception;
                if(cause!=null && cause.NativeErrorCode==1060)return "Not installed";
                throw;
            }
        }
    }
    static bool Supported() {
        const string hw=@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\";
        return (string)Registry.GetValue(hw+"BIOS","SystemManufacturer","")=="GPD"
            && (string)Registry.GetValue(hw+"BIOS","SystemProductName","")=="G1617-02"
            && (string)Registry.GetValue(hw+"BIOS","BIOSVersion","")=="2.08"
            && ((string)Registry.GetValue(hw+@"CentralProcessor\0","ProcessorNameString","")??"").Trim()=="AMD Ryzen AI 9 HX 370 w/ Radeon 890M";
    }
    static void Status(string label,string value,bool good) {
        Ink("  |",Dim);Ink("  "+label.PadRight(18)+" : ",ConsoleColor.Gray);
        Ink(value.PadRight(Width-23),good ? ConsoleColor.Green : ConsoleColor.Red); Ink("|\n",Dim);
    }
    static string[] Options(string service,bool supported){
        if(service=="Not installed")
            return supported ? new[]{"Install MiniGlow","Exit"} : new[]{"Exit"};
        return new[]{"Uninstall MiniGlow",service=="Running"?"Turn MiniGlow off":"Turn MiniGlow on","Exit"};
    }
    static int DefaultIndex(string[] options){return options.Length==3?1:0;}
    static void MenuRows(string[] options,int selected){
        for(int i=0;i<options.Length;i++){
            bool active=i==selected;
            string row=(active?" >  ":"    ")+(i+1)+"   "+options[i];
            Ink("  |",Dim); Ink("  ",ConsoleColor.Gray);
            if(active && !Console.IsOutputRedirected)Console.BackgroundColor=Cyan;
            Ink(row.PadRight(Width-4),active?ConsoleColor.Black:ConsoleColor.White);
            if(active && !Console.IsOutputRedirected)Console.ResetColor();
            Ink("  |\n",Dim);
        }
    }
    static int Panel(string service,string driver,bool supported,string[] options,int selected){
        Header();
        Line("STATUS",Cyan);
        Status("MiniGlow service",service,service=="Running");
        Status("PawnIO driver",driver,driver=="Running");
        Status("Hardware",supported?"Win Mini 2025 / HX 370 / BIOS 2.08":"Unsupported model or BIOS",supported);
        Rule('-');
        if(service=="Not installed"){
            if(supported){
                Line("Keeps the keyboard lit while the display is awake.");
                Line("Close EC tools first. Setup may install PawnIO.");
            }else Line("Requires GPD G1617-02 / HX 370 / BIOS 2.08.",ConsoleColor.Yellow);
        }else{
            Line(service=="Running"?"On  /  Light follows the screen and lid.":"Off  /  The normal keyboard timeout applies.");
            Line("Your on/off choice survives restarts.");
        }
        Rule('-');
        int row=Console.IsOutputRedirected?0:Console.CursorTop;
        MenuRows(options,selected);
        Rule('-');
        Line(options.Length>1?"Press a number, or use Up / Down and press Enter.":"Press 1 or Enter to exit.",Cyan,true);
        Rule('-');
        return row;
    }
    // Keyboard input is confined to this foreground installer.
    static int Navigate(ConsoleKey key,int count,ref int selected){
        if(key==ConsoleKey.Escape)return count-1;
        if(key==ConsoleKey.Enter)return selected;
        if(key==ConsoleKey.UpArrow)selected=(selected+count-1)%count;
        if(key==ConsoleKey.DownArrow)selected=(selected+1)%count;
        int n=(int)key-(int)ConsoleKey.D1;
        if(n<0 || n>=count)n=(int)key-(int)ConsoleKey.NumPad1;
        return n>=0 && n<count?n:-1;
    }
    static int Choose(string state,string driver,bool supported,string[] options){
        int selected=DefaultIndex(options);
        int row=Panel(state,driver,supported,options,selected);
        if(Console.IsInputRedirected){
            int n;
            return int.TryParse(Console.ReadLine(),out n) && n>0 && n<=options.Length?n-1:options.Length-1;
        }
        bool interactive=!Console.IsOutputRedirected;
        int bottom=interactive?Console.CursorTop:0;
        try{
            if(interactive)Console.CursorVisible=false;
            for(;;){
                int prior=selected;
                int result=Navigate(Console.ReadKey(true).Key,options.Length,ref selected);
                if(result>=0)selected=result;
                if(interactive && prior!=selected){
                    Console.SetCursorPosition(0,row);
                    MenuRows(options,selected);
                    Console.SetCursorPosition(0,bottom);
                }
                if(result>=0)return result;
            }
        }finally{if(interactive)Console.CursorVisible=true;}
    }
    static string Ask(string prompt) {
        Ink("\n  "+prompt+"  >  ",Cyan);
        Console.ResetColor();
        return (Console.ReadLine()??"").Trim().ToUpperInvariant();
    }
    static void Step(string text) {Ink("  +  ",Cyan);Ink(text+"\n",ConsoleColor.Gray);}
    static void Need(bool ok,string msg) {if(!ok)throw new InvalidOperationException(msg);}
    static byte[] Payload() {
        using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("MiniGlowService.exe"))
        using(var buffer=new MemoryStream()){
            s.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
    static string Hash(byte[] data){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
    }
    static byte[] Fetch(string url,string expected){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var client=new WebClient()){
            byte[] data=client.DownloadData(url);
            Need(Hash(data)==expected,"Download checksum mismatch. Nothing from this download was installed.");
            return data;
        }
    }
    static void WriteNew(string path,byte[] data){
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(data,0,data.Length);
    }
    static void ValidatePaths(){
        string path=(string)Registry.GetValue(ServiceKey,"ImagePath",null);
        Need(path==null || String.Equals(path,"\""+Binary+"\"",StringComparison.OrdinalIgnoreCase),
             "Another program uses this service name. No changes made.");
        if(Directory.Exists(Root))
            Need((File.GetAttributes(Root)&FileAttributes.ReparsePoint)==0,"Unexpected installation folder link.");
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr OpenSCManager(string machine,string database,uint access);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateService(IntPtr manager,string name,string title,uint access,uint type,uint start,
        uint error,string command,string group,IntPtr tag,string dependencies,string account,string password);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool DeleteService(IntPtr handle);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr OpenService(IntPtr manager,string name,uint access);
    static void Registration(bool create){
        IntPtr manager=OpenSCManager(null,null,create?3u:1u);
        if(manager==IntPtr.Zero)throw new Win32Exception();
        IntPtr service=IntPtr.Zero;
        try{
            service=create?CreateService(manager,Name,"MiniGlow - "+Product,4,16,2,1,
                "\""+Binary+"\"",null,IntPtr.Zero,"PawnIO\0\0",null,null):OpenService(manager,Name,0x10000);
            if(service==IntPtr.Zero)throw new Win32Exception();
            if(!create && !DeleteService(service))throw new Win32Exception();
        }finally{
            if(service!=IntPtr.Zero)CloseServiceHandle(service);
            CloseServiceHandle(manager);
        }
    }
    static void DeleteFile(string path){
        for(int i=0;;i++){
            try{File.Delete(path);return;}
            catch(IOException){if(i>=20)throw;Thread.Sleep(150);}
            catch(UnauthorizedAccessException){if(i>=20)throw;Thread.Sleep(150);}
        }
    }
    static void Unregister(){
        using(var sc=new ServiceController(Name)){
            if(sc.Status!=ServiceControllerStatus.Stopped){
                if(sc.Status!=ServiceControllerStatus.StopPending)sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(20));
            }
        }
        Registration(false);
    }
    static void Remove(){
        Step("Stopping MiniGlow...");
        Unregister();
        // Clean up the known 0.1 preview only, leaving all other startup items intact.
        using(var run=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",true)){
            if(run!=null && (string)run.GetValue(Name)=="\""+Binary+"\" --keys")run.DeleteValue(Name,false);
        }
        foreach(var proc in Process.GetProcessesByName("MiniGlowService")){
            using(proc){
                try{
                    if(proc.SessionId!=0 && String.Equals(proc.MainModule.FileName,Binary,StringComparison.OrdinalIgnoreCase)){
                        proc.Kill();proc.WaitForExit(5000);
                    }
                }catch(InvalidOperationException){}
            }
        }
        using(var pref=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\"+Name,true)){
            if(pref!=null)pref.DeleteValue("AlwaysOn",false);
        }
        DeleteFile(Binary); DeleteFile(Module);
        if(Directory.Exists(Root) && Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
        Step("MiniGlow removed. PawnIO was left in place.");
    }
    static void Install(){
        Need(Supported(),"This hardware profile is not supported.");
        byte[] payload=Payload();
        Step("Verifying the LpcIO module...");
        byte[] module=Fetch(ModuleUrl,ModuleHash);
        Directory.CreateDirectory(Root);
        ValidatePaths();
        if(!File.Exists(Driver) || State("PawnIO")=="Not installed"){
            Step("Opening official PawnIO setup. Follow its prompts.");
            string path=Path.Combine(Root,"PawnIO-"+Guid.NewGuid().ToString("N")+".exe");
            WriteNew(path,Fetch(DriverUrl,DriverHash));
            try{
                using(var p=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})){
                    p.WaitForExit();
                    Need(p.ExitCode!=3010,"Restart Windows and open MiniGlow Setup again.");
                    Need(p.ExitCode==0 && File.Exists(Driver),"PawnIO installation did not finish.");
                }
            }finally{DeleteFile(path);}
        }
        Step("Installing the automatic service...");
        bool created=false,wroteBinary=false,wroteModule=false;
        try{
            if(!File.Exists(Module)){WriteNew(Module,module);wroteModule=true;}
            Need(Hash(File.ReadAllBytes(Module))==ModuleHash,"Unexpected existing LpcIO.bin. Installation stopped.");
            if(!File.Exists(Binary)){WriteNew(Binary,payload);wroteBinary=true;}
            Need(Hash(File.ReadAllBytes(Binary))==Hash(payload),"Unexpected existing service file. Installation stopped.");
            Registration(true);created=true;
            using(var sc=new ServiceController(Name)){
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(15));
                Thread.Sleep(1000);
                sc.Refresh();
                Need(sc.Status==ServiceControllerStatus.Running,"Service stopped. Check the EC revision and close other EC tools.");
            }
        }catch{
            if(created)Unregister();
            if(wroteBinary)DeleteFile(Binary);
            if(wroteModule)DeleteFile(Module);
            throw;
        }
        Step("Running. You can close this window and keep the light on.");
    }
    static bool Elevated(){
        using(var id=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool ChangeServiceConfig(IntPtr service,uint type,uint start,uint error,
        string path,string group,IntPtr tag,string dependencies,string user,string password,string display);
    static void SetStartup(uint start){
        IntPtr manager=OpenSCManager(null,null,1);
        if(manager==IntPtr.Zero)throw new Win32Exception();
        IntPtr service=IntPtr.Zero;
        try{
            service=OpenService(manager,Name,2);
            if(service==IntPtr.Zero)throw new Win32Exception();
            if(!ChangeServiceConfig(service,uint.MaxValue,start,uint.MaxValue,null,null,
                IntPtr.Zero,null,null,null,null))throw new Win32Exception();
        }finally{
            if(service!=IntPtr.Zero)CloseServiceHandle(service);
            CloseServiceHandle(manager);
        }
    }
    static void Switch(bool on){
        uint old=Convert.ToUInt32(Registry.GetValue(ServiceKey,"Start",3));
        using(var sc=new ServiceController(Name)){
            Need(sc.Status==(on?ServiceControllerStatus.Stopped:ServiceControllerStatus.Running),
                 "Service state changed. Reopen the menu.");
            SetStartup(on?2u:3u); // Automatic when on, manual when off.
            try{
                if(on)sc.Start();else sc.Stop();
                ServiceControllerStatus target=on?ServiceControllerStatus.Running:ServiceControllerStatus.Stopped;
                sc.WaitForStatus(target,TimeSpan.FromSeconds(15));
                if(on)Thread.Sleep(900);
                sc.Refresh();
                Need(sc.Status==target,"Service changed state unexpectedly.");
            }catch{SetStartup(old);throw;}
        }
    }
    static int Preview(){
        string[] states={"Not installed","Running","Stopped","Not installed"};
        for(int i=0;i<states.Length;i++){
            bool ok=i!=3;
            string[] options=Options(states[i],ok);
            Panel(states[i],ok?"Running":"Not installed",ok,options,DefaultIndex(options));
            int count=options.Length,sel=0;
            Need(Navigate(ConsoleKey.UpArrow,count,ref sel)==-1 && sel==count-1,"Up wrap");
            Need(Navigate(ConsoleKey.DownArrow,count,ref sel)==-1 && sel==0,"Down wrap");
            Need(Navigate(ConsoleKey.Escape,count,ref sel)==count-1,"Escape");
            for(int j=0;j<count;j++){
                Need(Navigate((ConsoleKey)((int)ConsoleKey.D1+j),count,ref sel)==j,"Number");
                Need(Navigate((ConsoleKey)((int)ConsoleKey.NumPad1+j),count,ref sel)==j,"Numpad");
                Need(Navigate(ConsoleKey.Enter,count,ref sel)==j,"Enter");
                Navigate(ConsoleKey.DownArrow,count,ref sel);
            }
            Need(Navigate(ConsoleKey.D9,count,ref sel)==-1,"Invalid number");
        }
        Console.WriteLine("Service SHA-256: "+Hash(Payload()));
        return 0;
    }
    static void Apply(string action){
        Need(Elevated(),"Administrator approval is required.");
        using(var gate=new Mutex(false,@"Global\MiniGlow2025.Setup")){
            Need(gate.WaitOne(0),"Another setup is already running.");
            try{
                ValidatePaths();
                bool installed=State(Name)!="Not installed";
                Need(installed==(action!="--install"),"State changed. Reopen setup.");
                switch(action){
                    case "--install": Install();break;
                    case "--remove": Remove();break;
                    case "--on": Switch(true);break;
                    case "--off": Switch(false);break;
                    default:throw new ArgumentException("Unknown setup action.");
                }
            }finally{gate.ReleaseMutex();}
        }
    }
    static int Run(string[] args){
        if(args.Length==1 && args[0]=="--preview")return Preview();
        if(args.Length!=0){
            Need(args.Length==1,"Invalid arguments.");
            Apply(args[0]);return 0;
        }
        for(;;){
            string service=State(Name);
            bool installed=service!="Not installed", supported=Supported();
            string[] options=Options(service,supported);
            int choice=Choose(service,State("PawnIO"),supported,options);
            if(choice==options.Length-1)return 0;
            string action=choice==0?(installed?"--remove":"--install"):(service=="Running"?"--off":"--on");
            if(choice==0){
                if(installed)Step("Uninstall restores the normal timeout. PawnIO stays installed.");
                if(Ask(options[choice]+"? [Y/N]")!="Y")continue;
            }
            if(Elevated())Apply(action);
            else{
                var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,action);
                info.UseShellExecute=true;
                info.Verb="runas";
                try{
                    using(var child=Process.Start(info)){
                        child.WaitForExit();
                        if(child.ExitCode!=0 && Console.IsInputRedirected)return child.ExitCode;
                    }
                }catch(Win32Exception e){if(e.NativeErrorCode!=1223)throw;}
            }
            if(Console.IsInputRedirected)return 0;
        }
    }
    public static int Main(string[] args){
        try{return Run(args);}
        catch(Exception ex){
            Ink("\n  Setup stopped. "+ex.Message+"\n",ConsoleColor.Yellow);
            if(ex.InnerException!=null)Console.WriteLine("  "+ex.InnerException.Message);
            if(!Console.IsInputRedirected)Ask("Press Enter to close");
            return 1;
        }finally{Console.ResetColor();}
    }
}
