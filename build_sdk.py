"""Build the net48 x64 desktop app using a locally installed .NET SDK.
This script does not download or install compilers or system packages."""
from pathlib import Path as P
import subprocess,sys,os,shutil,argparse
here=P(__file__).resolve().parent
os.chdir(here)
def run(*args):subprocess.run([str(x) for x in args],check=True)
parser=argparse.ArgumentParser()
parser.add_argument('--nuget-root',default=str(P(os.environ.get('NUGET_PACKAGES',P.home()/'.nuget/packages'))))
parser.add_argument('--classic',action='store_true',help='Build the separate 0.6 WebView2 edition')
parser.add_argument('--test-surface',action='store_true',help='Compile the separate WPF visual test harness')
a=parser.parse_args()
if a.test_surface and a.classic:parser.error('The WPF controls belong to the Windows shortcut app.')
cache=P(a.nuget_root).resolve()
net=cache/'microsoft.netframework.referenceassemblies.net48/1.0.3/build/.NETFramework/v4.8'
wv=cache/'microsoft.web.webview2/1.0.3537.50'
if not (net/'mscorlib.dll').exists() or a.classic and not (wv/'lib/net462/Microsoft.Web.WebView2.Core.dll').exists():
 run('dotnet','restore','build/Dependencies.csproj' if a.classic else 'build/Shortcut.csproj','--packages',cache)
sdklist=subprocess.check_output(['dotnet','--list-sdks'],text=True).splitlines()
versions=[v for v in sdklist if v.startswith('8.')]
if not versions:raise SystemExit('Requires .NET SDK 8.x')
v,root=versions[-1].split(' [')
compiler=P(root.rstrip(']'))/v/'Roslyn/bincore/csc.dll'
out=here/('build/classic' if a.classic else 'build/bin')
out.mkdir(exist_ok=True,parents=True)
libs='mscorlib System System.Core System.Drawing System.Windows.Forms System.Xml WindowsBase UIAutomationClient UIAutomationTypes Accessibility'.split()
sources=sorted(P('source').glob('*.cs'))
extras=['-resource:shortcut/numerals.bin,Numerals']
manifest='shortcut/app.manifest'
if a.classic:
 run(sys.executable,'web/build.py')
 run(sys.executable,'build/checkdrop.py')
 libs.extend(['System.Web.Extensions','System.Runtime.Serialization','System.Net.Http'])
 managed=[wv/('lib/net462/Microsoft.Web.WebView2.'+kind+'.dll') for kind in ['Core','WinForms']]
 extras=['-resource:build/app.html,Page',*['-r:'+str(lib) for lib in managed]]
 manifest='source/app.manifest'
 for path in [*managed,wv/'runtimes/win-x64/native/WebView2Loader.dll']:shutil.copyfile(path,out/path.name)
 for doc in ['NOTICE.txt','LICENSE.txt']:shutil.copyfile(wv/doc,out/('WebView2-'+doc))
else:
 libs.extend(['PresentationCore','PresentationFramework','System.Xaml','WindowsFormsIntegration'])
 extras.append('-resource:shortcut/Island.xaml,Island')
 for art in sorted(P('shortcut/art').glob('*.png')):
  extras.append('-resource:'+art.as_posix()+',Pouch.'+art.stem)
 sources=[p for p in sources if p.name not in ('Program.cs','Overlay.cs')]+sorted(P('shortcut').glob('*.cs'))
target='SuiFu.exe'
if a.test_surface:
 target='SurfaceCheck.exe'
 sources.append(P('tests/SurfaceCheck.cs'))
 extras.extend(['-define:SUIFU_TEST_SURFACE','-main:SuiFu.SurfaceCheck'])
mrefs=['-r:'+str(net/(s+'.dll')) for s in libs]
run('dotnet',compiler,'-nologo','-optimize+','-platform:x64','-langversion:7.3','-noconfig','-nostdlib+','-utf8output','-deterministic+','-warn:4','-target:exe' if a.test_surface else '-target:winexe','-out:'+str(out/target),'-win32manifest:'+manifest,'-win32icon:'+('build/logo.ico' if a.classic else 'shortcut/SuiFu.ico'),*mrefs,*extras,*sources)
print('Built',out/target)
