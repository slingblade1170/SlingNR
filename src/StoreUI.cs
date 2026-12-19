using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Media;

namespace SlingNR;
public partial class MainWindow {
 LaunchPlan CurrentRoute(Game g){
  try{return StoreLaunch.Resolve(g,cfg.OfflineGog.Contains(g.Key));}
  catch(Exception ex)when(Library.BadRecord(ex)){return new(g.Store,null,"Rescan your game library. "+ex.Message);}
 }
 void UpdateLaunchButtons(Game g){
  var route=CurrentRoute(g);
  LaunchBtn.Content=route.External?"How to launch":route.Label=="Game"?"Launch game":"Play via "+route.Label;
  LaunchBtn.ToolTip=route.External?route.Help:"Start "+g.Name+" using "+route.Label;
  var canChoose=g.Store==Library.Gog&&!g.NeedsClient&&StoreLaunch.Resolve(g).Label=="GOG Galaxy";
  GogMode.Visibility=canChoose?Visibility.Visible:Visibility.Collapsed;
  GogMode.Content=cfg.OfflineGog.Contains(g.Key)?"Use Galaxy":"Use offline";
  GogMode.ToolTip="Switch how this GOG game starts. Only the preference in SlingNR changes.";
  InstallBtn.Content=profile.Channel=="Local snapshot"?(route.External?"Restore snapshot":"Restore & Play"):
    route.External?(g.HasMod?"Apply for ":"Install for ")+(g.IsXbox()?"Xbox":g.Store):
    g.HasMod?"Apply & Play":"Install & Play";
 }
 void ToggleGog(object sender,RoutedEventArgs e){
  if(busy||selected is not Game g||g.Store!=Library.Gog)return;
  if(!cfg.OfflineGog.Add(g.Key))cfg.OfflineGog.Remove(g.Key);
  cfg.Save();UpdateLaunchButtons(g);Say("Launch preference saved for "+g.Name+".");
 }
 void StoreInstructions(Game g,LaunchPlan route){
  Say("Start "+g.Name+" from "+route.Label+".");
  var msg=route.Help;
  if(g.HasMod&&!Plan.Paused(g))msg+="\n\nKeep SlingNR open on this game. "+
   (info?.Feeder(profile)==false?"Enable DLSS in the game's graphics settings. ":"")+
   "Play for a few minutes. Use View evidence to check for live neural processing.";
  Report("Launch with "+route.Label,msg);
 }
 void LaunchFromStore(Game g){
  var route=CurrentRoute(g);
  if(route.External){StoreInstructions(g,route);return;}
  try{
   if(!XboxOblivion.Present(g))throw new IOException("The game moved. Rescan before launching.");
   using var started=Process.Start(route.Command!);
   if(info!=null&&g.HasMod&&!Plan.Paused(g))StartWatch(g,info);
   Say("Launch requested using "+route.Label+". Waiting for the game to report fresh frames.");
  }catch(Exception ex)when(ex is System.ComponentModel.Win32Exception||Library.BadRecord(ex)){
   Say("Could not start "+g.Name+".");
   Report("Launch failed",ex.Message+"\n\nCheck that the game is installed and the correct store client is signed in. Launch it normally from your library and leave SlingNR open to verify. You do not need to reapply the mod.");
  }
 }

 void ManageFolders(object s,RoutedEventArgs e){
  if(busy)return;
  var w=PanelWindow("Store folders",out var body,out var bar,700,585);
  Para(body,"SlingNR scans installed games on this PC. Add a folder for custom locations. Only library preferences change here.");
  string[] options=[Library.Epic,Library.Gog,XboxOblivion.Store,Library.Ubisoft,Library.EA];
  var selectedStore=StoreFilter.SelectedItem as string;
  var store=Dropdown(body,"Store",options,options.Contains(selectedStore)?selectedStore!:
   selected?.IsXbox()==true?XboxOblivion.Store:Library.Epic);
  var hint=Para(body,"");
  void Describe(){
   hint.Text=(store.SelectedItem as string) switch{
    Library.Epic=>"Select the Epic Games library or a game folder containing .egstore. Use Epic to verify the game if records are missing.",
    Library.Gog=>"Select GOG Games, Galaxy's Games folder or a game folder containing goggame-*.info. For older offline installs without records use Add game.",
    XboxOblivion.Store=>"In Xbox, choose Manage > Files > Browse. Select XboxGames, the game folder or Content. Leave EXE permissions alone.",
    _=>"Select one installed game's folder. After applying changes, start the game from its client."
   };
  }
  store.SelectionChanged+=(_,_)=>Describe();Describe();
  body.Children.Add(new TextBlock{Text="Saved folders",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,8),Foreground=Brushes.White});
  var rows=new StackPanel();body.Children.Add(rows);
  bool changed=false;string? pick=null;
  void ListSaved(){
   rows.Children.Clear();
   if(cfg.Folders.Count==0)Para(rows,"No extra folders. Default locations are scanned automatically.");
   foreach(var f in cfg.Folders.ToArray()){
    var row=new DockPanel();rows.Children.Add(row);
    var remove=Act(row,"Forget",()=>{
     if(!Report("Forget this folder?",f.Path+"\n\nSlingNR will stop scanning this extra location. It will leave all game files and backups in place. Restore any managed games first or add this location again when you need it.","Forget"))return;
     cfg.Folders.Remove(f);changed=true;ListSaved();
    });
    DockPanel.SetDock(remove,Dock.Right);Para(row,f.Store+"\n"+f.Path);
   }
  }
  ListSaved();
  var status=Para(body,"");
  var browse=Act(bar,"Choose folder",()=>{},true);
  bool scanning=false;
  w.Closing+=(_,args)=>{if(scanning)args.Cancel=true;};
  browse.Click+=async(_,_)=>{
   var kind=(string)store.SelectedItem;
   var dlg=new OpenFolderDialog{Title="Choose the "+kind+" folder"};
   if(dlg.ShowDialog(w)!=true)return;
   var folder=new StoreFolder(kind,dlg.FolderName);
   try{
    scanning=true;browse.IsEnabled=store.IsEnabled=rows.IsEnabled=false;status.Text="Looking for installed games…";
    var found=await Task.Run(()=>Library.FolderGames(cfg,folder));
    if(found.Count==0){
     status.Text="";
     Report("No game found",kind+"\n"+folder.Path+"\n\n"+hint.Text+"\n\nIncomplete installs, ambiguous Xbox packages, protected system folders and linked folders can be unavailable. Leave Windows permissions unchanged.");
     return;
    }
    if(!cfg.Folders.Any(f=>f.Store==kind&&string.Equals(f.Path,folder.Path,StringComparison.OrdinalIgnoreCase)))
     cfg.Folders.Add(folder);
    pick=found[0].Key;changed=true;
   }catch(Exception ex){Report("Cannot add folder",ex.Message);return;}
   finally{scanning=false;browse.IsEnabled=store.IsEnabled=rows.IsEnabled=true;}
   w.Close();
  };
  w.ShowDialog();
  if(changed){
   if(pick!=null)cfg.Last=pick;
   cfg.Save();_=ScanAll(true);
  }
 }
}
