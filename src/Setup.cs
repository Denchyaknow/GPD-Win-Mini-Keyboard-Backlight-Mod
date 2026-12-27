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

[assembly: AssemblyProduct("GPD Win Mini Keyboard Backlight Mod")]
[assembly: AssemblyTitle("MiniGlow Setup")]
[assembly: AssemblyCompany("Dencho")]
[assembly: AssemblyDescription("Made by Dencho")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

static class Setup {
    const string Name = "MiniGlow2025";
    const string Product = "GPD Win Mini Keyboard Backlight Mod";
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
        Line("Made by Dencho  /  v1.2.0",ConsoleColor.Gray,true);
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
    const string BiosKey=@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS";
    static readonly string[] Fields={"SystemManufacturer","SystemProductName","BIOSVersion"};
    static string Field(string id){
        return Registry.GetValue(BiosKey,id,"") as string ?? "";
    }
    static bool KnownMini(string vendor,string model){
        return vendor.Trim().Equals("GPD",StringComparison.OrdinalIgnoreCase) &&
            (model.Trim().Equals("G1617-01",StringComparison.OrdinalIgnoreCase) ||
             model.Trim().Equals("G1617-02",StringComparison.OrdinalIgnoreCase));
    }
    static bool Supported(){
        // The PawnIO LpcIO module requires native x64. No SKU, CPU or BIOS whitelist.
        string processor=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment",
                                           "PROCESSOR_ARCHITECTURE","") as string;
        if(!Environment.Is64BitProcess || !String.Equals(processor,"AMD64",StringComparison.OrdinalIgnoreCase))
            return false;
        foreach(string field in Fields){
            string v=Field(field);
            if(String.IsNullOrWhiteSpace(v) || v.Length>=256)return false;
        }
        return Directory.Exists(@"C:\Program Files");
    }
    static string HardwareLabel(){
        string vendor=Field(Fields[0]).Trim(),model=Field(Fields[1]).Trim();
        string label=(KnownMini(vendor,model)?"Win Mini ":"Experimental / ")+model+" / BIOS "+Field(Fields[2]).Trim();
        label=System.Text.RegularExpressions.Regex.Replace(label,@"[^\x20-\x7e]","?");
        return label.Substring(0,Math.Min(Width-23,label.Length));
    }
    static void ConfirmProbe(){
        Need(!Console.IsInputRedirected,"Run setup interactively to check the keyboard light.");
        if(KnownMini(Field(Fields[0]),Field(Fields[1])))return;
        Ink("\n  Experimental hardware. Close all EC and fan tools first.\n",ConsoleColor.Yellow);
        Step("Only continue if you have verified IT5570 on ports 4E/4F.");
        Step("Even a read selects addresses on these ports. On unrelated");
        Step("hardware that can change other settings or cause damage.");
        Need(Ask("Type IT5570 to confirm that hardware, or Enter to cancel")=="IT5570","Cancelled.");
    }
    static int ProbeSample(string argument){
        var start=new ProcessStartInfo(Binary,argument){UseShellExecute=false,CreateNoWindow=true};
        using(var process=Process.Start(start)){
            process.WaitForExit();
            int result=process.ExitCode;
            switch(result){
                case 10:throw new Exception("Another MiniGlow session is active. Close it first.");
                case 11:throw new Exception("Unable to open PawnIO. Check the driver and module.");
                case 12:throw new Exception("Controller busy. Close EC utilities and retry.");
                case 13:throw new Exception("Controller ID or register values do not match the IT5570 timer layout.");
                case 14:throw new Exception("Enable dim or bright backlighting and leave it unchanged.");
                case 15:throw new Exception("The timer did not match the expected countdown or keypress reset.");
            }
            Need((result>>16)==1 && ((result>>8)&255)<255 && ((result&255)==127 || (result&255)==255),
                 "Controller test failed. No timer changes made.");
            return result;
        }
    }
    static int VerifyTimer(){
        Step("Turn the keyboard light on. Keep the screen awake.");
        Step("Press ENTER on the built-in keyboard, then leave it alone for 32 seconds.");
        Step("Press Escape to cancel before starting.");
        // A backlight shortcut can also send a normal key to the console.
        ConsoleKey key;
        while((key=Console.ReadKey(true).Key)!=ConsoleKey.Enter)
            Need(key!=ConsoleKey.Escape,"Test cancelled.");
        Step("Watching the timer without changing it...");
        int sample=ProbeSample("--probe");
        while(Console.KeyAvailable)Console.ReadKey(true);
        Step("Did the light go out at about 30 seconds?");
        Step("Press Y on the built-in keyboard only if it did. Any other key cancels.");
        Need(Console.ReadKey(true).Key==ConsoleKey.Y,"Light not confirmed. No service installed.");
        Need(ProbeSample("--reset")==sample,"Brightness or EC revision changed. No service installed.");
        return (sample>>8)&255;
    }
    static void SaveProfile(int revision){
        // No serial number or input data is stored. SCM removes this key on uninstall.
        string path=ServiceKey+@"\Parameters";
        foreach(string field in Fields)Registry.SetValue(path,field,Field(field),RegistryValueKind.String);
        Registry.SetValue(path,"ECRevision",revision,RegistryValueKind.DWord);
    }
    static void Status(string label,string value,bool good) {
        Ink("  |",Dim);Ink("  "+label.PadRight(18)+" : ",ConsoleColor.Gray);
        Ink(value.PadRight(Width-23),good ? ConsoleColor.Green : ConsoleColor.Red); Ink("|\n",Dim);
    }
    static string[] Options(string service,bool supported,bool broken=false){
        if(broken)return new[]{"Uninstall broken PawnIO","Exit"};
        if(service==Orphan)return supported?new[]{"Repair MiniGlow","Remove leftover MiniGlow files","Exit"}:
            new[]{"Remove leftover MiniGlow files","Exit"};
        if(service=="Not installed")
            return supported ? new[]{"Install MiniGlow","Exit"} : new[]{"Exit"};
        return new[]{"Uninstall MiniGlow",service=="Running"?"Turn MiniGlow off":"Turn MiniGlow on","Exit"};
    }
    static int DefaultIndex(string[] options){return options[0]=="Repair MiniGlow"?0:options.Length==3?1:0;}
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
        Status("Hardware",supported?HardwareLabel():"Missing platform information",supported && KnownMini(Field(Fields[0]),Field(Fields[1])));
        Rule('-');
        if(driver==MissingDriver){
            Line("PawnIO is listed in Windows, but its driver is missing.");
            Line(options[0]=="Uninstall broken PawnIO"?"Remove the stale entry, then reopen setup to reinstall.":"Check PawnIO in Windows Settings > Apps before retrying.");
        }else if(service==Orphan){
            Line("MiniGlow files remain but the service is missing.");
            Line("Repair restores the service. Cleanup leaves PawnIO alone.");
        }else if(service=="Not installed"){
            if(supported){
                Line("Setup checks the 30-second timer before enabling writes.");
                Line("Close EC tools first. Setup may install PawnIO.");
            }else Line("Requires native x64 Windows and SMBIOS platform details.",ConsoleColor.Yellow);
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
    const string PawnKey=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
    const string PawnRemove=@"C:\Program Files\PawnIO\uninstall.exe";
    const string Orphan="Files only";
    const string MissingDriver="App present / driver missing";
    static bool IsKnown(string path,string expected){
        return File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0
            && Hash(File.ReadAllBytes(path))==expected;
    }
    static bool BrokenPawn(){
        return State("PawnIO")=="Not installed" && Registry.GetValue(PawnKey,"DisplayVersion",null)!=null;
    }
    static bool CanRemovePawn(){
        return BrokenPawn() && (string)Registry.GetValue(PawnKey,"DisplayVersion","")=="2.2.0.0"
            && IsKnown(PawnRemove,DriverHash);
    }
    static void CleanupPawn(){
        Need(CanRemovePawn(),"PawnIO changed or its installer is unknown. Use Windows Installed apps.");
        Need(Ask("Remove the shared PawnIO app with its official uninstaller? [Y/N]")=="Y","Cancelled.");
        Need(CanRemovePawn(),"Driver state changed. Reopen setup.");
        using(var p=Process.Start(new ProcessStartInfo(PawnRemove,"-uninstall"){UseShellExecute=true})){
            p.WaitForExit();
            Need(p.ExitCode!=3010,"Restart Windows to finish uninstalling PawnIO.");
            Need(p.ExitCode==0 && !BrokenPawn(),"PawnIO removal was not completed.");
        }
    }
    static bool RecognizedBinary(string hash){
        return hash==Hash(Payload())
            || hash=="710C4B85738C4F1AF9FDE72D79F54404373220E9BD4911DBF73E487E7B7A7819" // 1.0 - 1.1.1
            || hash=="534F5BA64A511B70D360C82817F8EFEED9E20DDB06E2B1CAF3C5E4ADDE6325F4" // 0.2.0
            || hash=="8757239EA213762F08A7D05B33F17252AC700C190790C51A9853D971257173AE" // 0.1.2
            || hash=="77E935DA70FF3EB74D561DD8A244EC955FC7BFEE0BB1E3DF8603EA1813E043DB"; // 0.1.0/1
    }
    static void CheckLeftovers(){
        if(File.Exists(Binary)){
            Need((File.GetAttributes(Binary)&FileAttributes.ReparsePoint)==0 &&
                RecognizedBinary(Hash(File.ReadAllBytes(Binary))),"Unknown service file. Left untouched.");
        }
        if(File.Exists(Module))Need(IsKnown(Module,ModuleHash),"Unknown LpcIO module. Left untouched.");
    }
    static void CleanStagedInstallers(){
        if(!Directory.Exists(Root))return;
        foreach(string path in Directory.GetFiles(Root,"PawnIO-*.exe")){
            Guid id;
            if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path).Substring(7),"N",out id))continue;
            try{
                if(IsKnown(path,DriverHash) && Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)).Length==0)
                    File.Delete(path);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static void RemoveLeftovers(){
        Need(State(Name)=="Not installed","Service state changed.");
        CheckLeftovers();
        if(File.Exists(Binary))DeleteFile(Binary);
        if(File.Exists(Module))DeleteFile(Module);
        CleanStagedInstallers();
        if(Directory.Exists(Root) && Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
    }
    static void EnsurePawn(){
        if(File.Exists(Driver) && State("PawnIO")!="Not installed")return;
        Need(!BrokenPawn(),"PawnIO has an app entry but no driver. Remove the broken entry, then retry.");
        Step("Opening official PawnIO setup. Follow its prompts.");
        string path=Path.Combine(Root,"PawnIO-"+Guid.NewGuid().ToString("N")+".exe");
        WriteNew(path,Fetch(DriverUrl,DriverHash));
        try{
            using(var p=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})){
                p.WaitForExit();
                Need(p.ExitCode!=3010,"Restart Windows and open MiniGlow Setup again.");
                Need(p.ExitCode==0 && File.Exists(Driver) && State("PawnIO")!="Not installed",
                    "PawnIO driver was not registered. Reopen setup and check its status.");
            }
        }finally{DeleteFile(path);}
    }
    static void Install(){
        Need(Supported(),"Native Windows x64 and SMBIOS details are required.");
        ConfirmProbe();
        CheckLeftovers();
        byte[] payload=Payload();
        Step("Verifying the LpcIO module...");
        byte[] module=File.Exists(Module)?null:Fetch(ModuleUrl,ModuleHash);
        Directory.CreateDirectory(Root);
        ValidatePaths();
        EnsurePawn();
        using(var driver=new ServiceController("PawnIO")){
            if(driver.Status==ServiceControllerStatus.Stopped)driver.Start();
            driver.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(15));
        }
        CleanStagedInstallers();
        string backup=null;
        Step("Preparing the hardware check...");
        bool created=false,wroteBinary=false,wroteModule=false;
        try{
            if(!File.Exists(Module)){WriteNew(Module,module);wroteModule=true;}
            Need(Hash(File.ReadAllBytes(Module))==ModuleHash,"Unexpected existing LpcIO.bin. Installation stopped.");
            if(File.Exists(Binary) && !IsKnown(Binary,Hash(payload))){
                CheckLeftovers();
                string saved=Binary+"."+Guid.NewGuid().ToString("N")+".bak";
                File.Move(Binary,saved);
                backup=saved;
            }
            if(!File.Exists(Binary)){WriteNew(Binary,payload);wroteBinary=true;}
            Need(Hash(File.ReadAllBytes(Binary))==Hash(payload),"Unexpected existing service file. Installation stopped.");
            int revision=VerifyTimer();
            Step("Timer verified. Installing the automatic service...");
            Registration(true);created=true;
            SaveProfile(revision);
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
            if(backup!=null)File.Move(backup,Binary);
            if(wroteModule)DeleteFile(Module);
            throw;
        }
        if(backup!=null)DeleteFile(backup);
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
        Need(Options(Orphan,true)[0]=="Repair MiniGlow" && Options(Orphan,true)[1]=="Remove leftover MiniGlow files","Repair menu");
        Need(Options("Not installed",true,true)[0]=="Uninstall broken PawnIO","Orphan driver");
        Need(KnownMini("GPD","G1617-01") && KnownMini("GPD","G1617-02") && !KnownMini("Other","G1617-02"),"Hardware hints");
        Need(!RecognizedBinary("unknown"),"Unknown file guard");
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
                if(action=="--cleanup-pawn"){CleanupPawn();return;}
                if(action=="--cleanup-files"){RemoveLeftovers();return;}
                Need(installed==(action!="--install"),"State changed. Reopen setup.");
                if(action=="--on" && State("PawnIO")=="Not installed")EnsurePawn();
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
            if(!installed && (File.Exists(Binary)||File.Exists(Module)))service=Orphan;
            bool broken=BrokenPawn();
            string[] options=Options(service,supported,broken && CanRemovePawn());
            int choice=Choose(service,broken?MissingDriver:State("PawnIO"),supported,options);
            if(choice==options.Length-1)return 0;
            string action=choice==0?(installed?"--remove":"--install"):(service=="Running"?"--off":"--on");
            if(options[choice]=="Uninstall broken PawnIO")action="--cleanup-pawn";
            if(options[choice]=="Remove leftover MiniGlow files")action="--cleanup-files";
            if(action=="--cleanup-pawn")Step("PawnIO is shared. Close all hardware utilities before confirming.");
            else if(choice==0 || action=="--cleanup-files"){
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
