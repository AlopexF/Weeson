using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
partial class Shell {
 void ArtKeys(KeyEventArgs e){
  if(!W.IsActive)return;
  var ctrl=Keyboard.Modifiers==ModifierKeys.Control;
  if(e.Key==Key.F5&&lib!=null){OpenLibrary(lib.Root,false);e.Handled=true;return;}
  if(ctrl&&e.Key==Key.F){Input("Find").Focus();Input("Find").SelectAll();e.Handled=true;return;}
  if(ctrl&&e.Key==Key.P){OpenQuickSwitch();e.Handled=true;return;}
  if(ctrl&&e.Key==Key.S){if(!artWorking)Btn("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;return;}
  if(ctrl&&e.Key==Key.O){PickFiles();e.Handled=true;return;}
  if(e.Key==Key.Escape){if(artWorking||!Flush())return;selection.Clear();if(Input("Find").Text!="")Input("Find").Clear();SelectVisual();Display();art.Focus();e.Handled=true;return;}
  if(Keyboard.FocusedElement is TextBox)return;
  if(ctrl&&e.Key==Key.V){PasteArt();e.Handled=true;return;}
  if(artWorking||lib==null)return;
  if(ctrl&&e.Key==Key.A){if(!Flush())return;selection=new HashSet<string>(found.Skip(page*pageSize).Take(pageSize).Select(it=>it.Key));SelectVisual();Display();e.Handled=true;}
  if(e.Key==Key.Delete&&selection.Count>0){TrashArt();e.Handled=true;}
  if(e.Key==Key.Space&&selection.Count==1){Zoom(selection.First());e.Handled=true;}
  if(e.Key>=Key.D0&&e.Key<=Key.D5&&selection.Count>0){SetRating((int)e.Key-(int)Key.D0);e.Handled=true;}
 }


 IEnumerable<string> Parts(string album){
  string next="";foreach(string sub in album.Split('/')){if(sub.Length==0)continue;next=next==""?sub:next+"/"+sub;yield return next;}
 }
 string[] Albums(){return lib.Items.Where(x=>!x.Trash).SelectMany(x=>x.Folders().SelectMany(Parts)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();}
 void NavLabel(string text){A<StackPanel>("Nav").Children.Add(new TextBlock{Text=text,Foreground=C("#777B82"),Margin=new Thickness(11,21,0,7),FontSize=12});}
 Button NavRow(string name,string val,string icon,int count,int indent=0,string textOverride=null){
  bool active=kind==name&&key==val;string text=textOverride??(val.Length>0?val.Split('/').Last():name);var grid=new Grid();
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(23+indent)});
  grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var sym=new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=14,Foreground=C(active?"#6650B8":name=="分类"?"#6650B8":"#777B82"),Margin=new Thickness(indent,0,0,0)};
  var label=new TextBlock{Text=text,Foreground=C(active?"#202124":"#34363A"),TextTrimming=TextTrimming.CharacterEllipsis};
  var number=new TextBlock{Text=count.ToString(),FontSize=11.5,Foreground=C(active?"#BFB3E7":"#777B82"),Margin=new Thickness(4,0,0,0)};
  Grid.SetColumn(label,1);Grid.SetColumn(number,2);grid.Children.Add(sym);grid.Children.Add(label);grid.Children.Add(number);
  var b=new Button{Content=grid,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=active?C("#E0E3E8"):Brushes.Transparent,BorderBrush=Brushes.Transparent,Padding=new Thickness(10,8,9,8),Margin=new Thickness(0,1,0,1),ToolTip=val==""?name:val};
  b.Click+=(s,e)=>Navigate(name,val);navButtons[name+"\0"+val]=b;A<StackPanel>("Nav").Children.Add(b);return b;
 }
 void MakeNav(){
  var nav=A<StackPanel>("Nav");nav.Children.Clear();navButtons.Clear();
  var live=lib.Items.Where(x=>!x.Trash).ToArray();int j=0;
  foreach(string f in filters){string icon=symbols[j++];if(f=="随机模式")continue;NavRow(f,"",icon,lib.Items.Count(it=>Group(it,f,"")));}
  NavLabel("分类");
  var albums=live.SelectMany(it=>it.Folders().SelectMany(Parts).Distinct(StringComparer.OrdinalIgnoreCase).Select(folder=>Tuple.Create(folder,it.Key))).GroupBy(x=>x.Item1,StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Key,StringComparer.OrdinalIgnoreCase).ToList();
  foreach(var a in albums)NavRow("分类",a.Key,"\uE8B7",a.Select(x=>x.Item2).Distinct(StringComparer.Ordinal).Count(),Math.Min(34,a.Key.Count(c=>c=='/')*12));
  if(albums.Count==0)nav.Children.Add(new TextBlock{Text="在右侧填写分类即可创建",Foreground=C("#777B82"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(10,5,6,0),FontSize=12});
  var tags=live.SelectMany(it=>it.Labels()).GroupBy(x=>x,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase);
  var recent=lib.TagCatalog.Where(x=>tags.ContainsKey(x.Name)&&x.LastUsedUtc!=DateTime.MinValue).OrderByDescending(x=>x.LastUsedUtc).Take(8).ToList();
  if(recent.Count>0){NavLabel("最近使用");foreach(var tag in recent){var row=NavRow("标签",tag.Name,"\uE8EC",tags[tag.Name]);AddTagMenu(row,tag.Name,tag.Group);}}
  var groups=lib.TagCatalog.Where(x=>tags.ContainsKey(x.Name)&&x.Group!="").GroupBy(x=>x.Group,StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Key,StringComparer.OrdinalIgnoreCase).ToList();
  foreach(var group in groups){NavLabel(group.Key);foreach(var entry in group.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)){var row=NavRow("标签",entry.Name,"\uE8EC",tags[entry.Name]);AddTagMenu(row,entry.Name,entry.Group);}}
  var groupedNames=new HashSet<string>(groups.SelectMany(g=>g.Select(x=>x.Name)),StringComparer.OrdinalIgnoreCase);var ungrouped=tags.Where(x=>!groupedNames.Contains(x.Key)).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToList();
  if(ungrouped.Count>0)NavLabel("标签");foreach(var tag in ungrouped){var row=NavRow("标签",tag.Key,"\uE8EC",tag.Value);AddTagMenu(row,tag.Key,"");}
  if(tags.Count==0)nav.Children.Add(new TextBlock{Text="标记后显示在这里",Foreground=C("#777B82"),Margin=new Thickness(10,5,0,0),FontSize=12});
  var header=new Grid{Margin=new Thickness(10,20,2,4),Height=27};header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  header.Children.Add(new TextBlock{Text="智能资料夹",Foreground=C("#777B82"),FontSize=12,VerticalAlignment=VerticalAlignment.Center});
  var add=new Button{Content="＋",Padding=new Thickness(5,1,5,1),Style=(Style)art.FindResource(typeof(Button)),ToolTip="新建智能资料夹"};Grid.SetColumn(add,1);add.Click+=(s,e)=>OpenSmartFolderEditor(null);header.Children.Add(add);nav.Children.Add(header);
  foreach(var rule in lib.SmartFolders.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)){
   var row=NavRow("智能资料夹",rule.Id,"\uE8B7",live.Count(it=>MatchesSmartFolder(it,rule)),0,rule.Name);
   row.MouseRightButtonDown+=(s,e)=>{e.Handled=true;OpenSmartFolderMenu(row,rule);};
  }
 }
 void AddTagMenu(Button target,string tag,string currentGroup){
  var menu=new ContextMenu{Background=C("#F8F9FA"),Foreground=C("#202124"),BorderBrush=C("#D6D9DF"),PlacementTarget=target};
  var assign=new MenuItem{Header=String.IsNullOrEmpty(currentGroup)?"设置分组…":"更改分组…",Padding=new Thickness(8,6,18,6)};assign.Click+=(s,e)=>SetTagGroup(tag,currentGroup);menu.Items.Add(assign);
  if(!String.IsNullOrEmpty(currentGroup)){var clear=new MenuItem{Header="移出分组",Padding=new Thickness(8,6,18,6)};clear.Click+=(s,e)=>{try{lib.SetTagGroup(tag,"");MakeNav();UpdateNavSelection();Tell("标签已移出分组。");}catch(Exception ex){Tell("标签分组保存失败："+ex.Message);}};menu.Items.Add(clear);}
  target.ContextMenu=menu;
 }
 void SetTagGroup(string tag,string currentGroup){
  var dialog=new Window{Owner=W,Title="设置标签分组",Width=390,Height=210,MinWidth=350,MinHeight=180,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=C("#F3F4F6"),FontFamily=W.FontFamily};var root=new DockPanel{Margin=new Thickness(18)};dialog.Content=root;
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  root.Children.Add(new TextBlock{Text="标签「"+tag+"」的分组（留空则显示在未分组标签中）",Foreground=C("#34363A"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
  var name=new TextBox{Text=currentGroup,MaxLength=60,Padding=new Thickness(9,7,9,7),Style=(Style)art.FindResource(typeof(TextBox))};root.Children.Add(name);
  var cancel=new Button{Content="取消",Margin=new Thickness(0,12,8,0)};cancel.Click+=(s,e)=>dialog.DialogResult=false;footer.Children.Add(cancel);
  var save=new Button{Content="保存分组",Background=C("#6650B8"),Foreground=Brushes.White,BorderBrush=C("#6650B8"),Margin=new Thickness(0,12,0,0)};save.Click+=(s,e)=>{try{lib.SetTagGroup(tag,name.Text);dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"标签分组");}};footer.Children.Add(save);
  if(dialog.ShowDialog()==true){MakeNav();UpdateNavSelection();Tell("标签分组已保存。");}
 }
 void UpdateNavSelection(){
  foreach(var row in navButtons){
   bool active=row.Key==kind+"\0"+key;row.Value.Background=active?C("#E0E3E8"):Brushes.Transparent;
   var grid=row.Value.Content as Grid;if(grid==null)continue;
   ((TextBlock)grid.Children[0]).Foreground=C(active?"#6650B8":row.Key.StartsWith("分类\0",StringComparison.Ordinal)?"#6650B8":"#777B82");
   ((TextBlock)grid.Children[1]).Foreground=C(active?"#202124":"#34363A");
   ((TextBlock)grid.Children[2]).Foreground=C(active?"#BFB3E7":"#777B82");
  }
  UpdateQuickFilterButtons();
 }
 void UpdateQuickFilterButtons(){
  SetQuickFilter("RatingSortQuick",sort=="评分优先");SetQuickFilter("RandomQuick",kind=="随机模式"&&sort=="随机顺序");
 }
 void SetQuickFilter(string name,bool active){
  var button=Btn(name);
  button.Background=active?C("#E5E1F2"):Brushes.Transparent;
  button.BorderBrush=active?C("#D4CBEA"):Brushes.Transparent;
 }
 bool Group(ArtItem it,string group,string value){
  if(group=="回收站")return it.Trash;if(it.Trash)return false;
  switch(group){
   case "未分类":return it.Folders().Length==0;
   case "最近 7 天":return it.Imported>=DateTime.UtcNow.AddDays(-7);
   case "未标记":return it.Labels().Length==0;
   case "随机模式":return true;
   case "分类":return it.Folders().Any(album=>album==value||album.StartsWith(value+"/",StringComparison.OrdinalIgnoreCase));
   case "标签":return it.Labels().Contains(value,StringComparer.OrdinalIgnoreCase);
   case "智能资料夹":var rule=lib.SmartFolders.FirstOrDefault(x=>x.Id==value);return rule!=null&&MatchesSmartFolder(it,rule);
   default:return true;
  }
 }
 bool MatchesSmartFolder(ArtItem it,SmartFolderRule rule){
  var checks=new List<bool>();
  if(rule.TitleContains!="")checks.Add((it.Title+" "+it.Original).IndexOf(rule.TitleContains,StringComparison.OrdinalIgnoreCase)>=0);
  if(rule.TagContains!="")checks.Add(it.Labels().Any(tag=>tag.IndexOf(rule.TagContains,StringComparison.OrdinalIgnoreCase)>=0));
  if(rule.Color!="")checks.Add(ColorDistance(it.Palette,rule.Color)<=10000);
  if(rule.Extension!="")checks.Add(String.Equals(it.Ext,rule.Extension,StringComparison.OrdinalIgnoreCase));
  return checks.Count>0&&(rule.MatchAny?checks.Any(v=>v):checks.All(v=>v));
 }
 void OpenSmartFolderMenu(Button target,SmartFolderRule rule){
  var menu=new ContextMenu{Background=C("#F8F9FA"),Foreground=C("#202124"),BorderBrush=C("#D6D9DF"),PlacementTarget=target,Placement=System.Windows.Controls.Primitives.PlacementMode.Right};
  var edit=new MenuItem{Header="编辑规则",Padding=new Thickness(8,6,18,6)};edit.Click+=(s,e)=>OpenSmartFolderEditor(rule);menu.Items.Add(edit);
  var remove=new MenuItem{Header="删除智能资料夹",Padding=new Thickness(8,6,18,6)};remove.Click+=(s,e)=>{
   if(MessageBox.Show(W,"删除「"+rule.Name+"」规则？素材和图库内容不会删除。","删除智能资料夹",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   try{lib.SaveSmartFolders(lib.SmartFolders.Where(x=>x.Id!=rule.Id).ToList());if(kind=="智能资料夹"&&key==rule.Id){kind=filters[0];key="";}MakeNav();UpdateResults();}
   catch(Exception ex){Tell("删除规则失败："+ex.Message);}
  };menu.Items.Add(remove);menu.IsOpen=true;
 }
 void OpenSmartFolderEditor(SmartFolderRule existing){
  if(lib==null||artWorking||aiWorking)return;
  var dialog=new Window{Owner=W,Title=existing==null?"新建智能资料夹":"编辑智能资料夹",Width=520,Height=540,MinWidth=470,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=C("#F3F4F6"),FontFamily=W.FontFamily};
  var root=new DockPanel{Margin=new Thickness(20)};dialog.Content=root;var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  var stack=new StackPanel();root.Children.Add(stack);
  Action<string> label=text=>stack.Children.Add(new TextBlock{Text=text,Foreground=C("#62666D"),Margin=new Thickness(1,12,0,5)});
  Func<string,string,TextBox> field=(caption,value)=>{label(caption);var box=new TextBox{Text=value??"",Padding=new Thickness(9,7,9,7),Style=(Style)art.FindResource(typeof(TextBox))};stack.Children.Add(box);return box;};
  var name=field("名称",existing==null?"":existing.Name);name.MaxLength=60;
  label("条件逻辑");var logic=new ComboBox{ItemsSource=new[]{"满足全部条件","满足任一条件"},SelectedIndex=existing!=null&&existing.MatchAny?1:0,Padding=new Thickness(8,5,8,5)};stack.Children.Add(logic);
  var title=field("标题或原文件名包含",existing==null?"":existing.TitleContains);title.MaxLength=120;
  var tag=field("标签包含",existing==null?"":existing.TagContains);tag.MaxLength=80;
  var autoTags=field("匹配后自动追加标签（可留空）",existing==null?"":existing.AutoTags);autoTags.MaxLength=750;
  var color=field("代表色相近（可留空）",existing==null?"":existing.Color);color.MaxLength=7;
  label("文件格式");var formats=new ComboBox{ItemsSource=new[]{"全部格式",".jpg",".jpeg",".png",".gif",".bmp",".tif",".tiff",".webp",".jfif"},SelectedItem=existing==null||existing.Extension==""?"全部格式":existing.Extension,Padding=new Thickness(8,5,8,5)};stack.Children.Add(formats);
  var footerNote=new TextBlock{Text="规则保存在图库目录，匹配内容会随素材自动更新。",Foreground=C("#62666D"),Margin=new Thickness(0,12,0,0),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(footerNote,Dock.Bottom);root.Children.Add(footerNote);
  var cancel=new Button{Content="取消",Margin=new Thickness(0,0,8,0)};cancel.Click+=(s,e)=>dialog.DialogResult=false;footer.Children.Add(cancel);
  var save=new Button{Content="保存规则",Background=C("#6650B8"),Foreground=Brushes.White,BorderBrush=C("#6650B8"),FontWeight=FontWeights.SemiBold};save.Click+=(s,e)=>{
   string n=name.Text.Trim(),c=color.Text.Trim();if(n==""||n.Length>60){MessageBox.Show(dialog,"请输入 1 到 60 个字符的名称。","规则无效");return;}
   if(c!=""&&!Regex.IsMatch(c,"^#[0-9A-Fa-f]{6}$")){MessageBox.Show(dialog,"代表色请使用 #RRGGBB 格式。","规则无效");return;}
   string ext=formats.SelectedItem as string??"全部格式";ext=ext=="全部格式"?"":ext;
   if(title.Text.Trim()==""&&tag.Text.Trim()==""&&c==""&&ext==""){MessageBox.Show(dialog,"至少填写一个筛选条件。","规则无效");return;}
   if(lib.SmartFolders.Any(x=>x.Id!=(existing==null?"":existing.Id)&&String.Equals(x.Name,n,StringComparison.OrdinalIgnoreCase))){MessageBox.Show(dialog,"智能资料夹名称已存在。","规则无效");return;}
   var rule=existing==null?new SmartFolderRule{Id=Guid.NewGuid().ToString("N")}:new SmartFolderRule{Id=existing.Id};rule.Name=n;rule.TitleContains=title.Text.Trim();rule.TagContains=tag.Text.Trim();rule.Color=c;rule.Extension=ext;rule.MatchAny=logic.SelectedIndex==1;rule.AutoTags=string.Join(", ",ArtItem.Split(autoTags.Text));
   var rules=lib.SmartFolders.Where(x=>x.Id!=rule.Id).ToList();rules.Add(rule);
   try{lib.SaveSmartFolders(rules);dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,"保存规则失败："+ex.Message,"凤凰座A");}
  };footer.Children.Add(save);
  if(dialog.ShowDialog()==true){MakeNav();UpdateNavSelection();if(kind=="智能资料夹")UpdateResults();Tell("智能资料夹规则已保存。素材没有被复制或修改。");}
 }
 void OpenQuickSwitch(){
  if(lib==null||artWorking||aiWorking)return;var targets=new List<QuickTarget>();
  foreach(string folder in Albums())targets.Add(new QuickTarget{Kind="分类",Key=folder,Title="文件夹  ·  "+folder,Search=folder});
  foreach(string tag in lib.Items.Where(it=>!it.Trash).SelectMany(it=>it.Labels()).Distinct(StringComparer.OrdinalIgnoreCase))targets.Add(new QuickTarget{Kind="标签",Key=tag,Title="标签  ·  "+tag,Search=tag});
  foreach(var rule in lib.SmartFolders)targets.Add(new QuickTarget{Kind="智能资料夹",Key=rule.Id,Title="智能资料夹  ·  "+rule.Name,Search=rule.Name});
  foreach(var item in lib.Items.Where(it=>!it.Trash))targets.Add(new QuickTarget{Kind="素材",Key=item.Key,Title="素材  ·  "+item.Title,Search=item.Title+" "+item.Original+" "+item.Tags+" "+String.Join(" ",item.Folders())});
  var dialog=new Window{Owner=W,Title="快速切换",Width=570,Height=580,MinWidth=450,MinHeight=380,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=C("#F3F4F6"),FontFamily=W.FontFamily};
  var root=new DockPanel{Margin=new Thickness(16)};dialog.Content=root;var query=new TextBox{MaxLength=120,Padding=new Thickness(10,8,10,8),Style=(Style)art.FindResource(typeof(TextBox)),ToolTip="搜索文件夹、标签、智能资料夹或素材"};DockPanel.SetDock(query,Dock.Top);root.Children.Add(query);
  var help=new TextBlock{Text="搜索分类、标签、智能资料夹和素材标题 · Enter 打开 · Esc 关闭",Foreground=C("#62666D"),Margin=new Thickness(1,8,0,0)};DockPanel.SetDock(help,Dock.Bottom);root.Children.Add(help);
  var list=new ListBox{Margin=new Thickness(0,10,0,0),BorderBrush=C("#D6D9DF"),Background=C("#F8F9FA")};root.Children.Add(list);var visible=new List<QuickTarget>();
  Action refresh=()=>{list.Items.Clear();visible=targets.Where(t=>query.Text.Trim()==""||t.Search.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).Take(100).ToList();foreach(var target in visible)list.Items.Add(new ListBoxItem{Content=target.Title,Tag=target,Padding=new Thickness(8,7,8,7)});if(list.Items.Count>0)list.SelectedIndex=0;};
  query.TextChanged+=(s,e)=>refresh();refresh();QuickTarget chosen=null;
  Action open=()=>{var row=list.SelectedItem as ListBoxItem;if(row==null)return;chosen=row.Tag as QuickTarget;dialog.DialogResult=true;};
  list.MouseDoubleClick+=(s,e)=>open();dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){dialog.DialogResult=false;e.Handled=true;}else if(e.Key==Key.Enter){open();e.Handled=true;}};
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  var close=new Button{Content="关闭",Padding=new Thickness(14,7,14,7)};close.Click+=(s,e)=>dialog.DialogResult=false;footer.Children.Add(close);
  if(dialog.ShowDialog()!=true||chosen==null)return;
  if(chosen.Kind!="素材"){Navigate(chosen.Kind,chosen.Key);return;}
  if(!Flush())return;ResetAll();int index=found.FindIndex(it=>it.Key==chosen.Key);if(index<0){Tell("素材当前不可用，可能已移至回收站。");return;}
  page=index/pageSize;Display();RenderWall();Pick(chosen.Key,ModifierKeys.None);Border card;if(cards.TryGetValue(chosen.Key,out card))A<ScrollViewer>("Wall").ScrollToVerticalOffset(Math.Max(0,Canvas.GetTop(card)-16));
 }
 void Navigate(string mode,string value){CancelSmartSearch();if(!Flush()||artWorking)return;kind=mode;key=value;if(mode=="标签"){try{lib.MarkTagUsed(value);MakeNav();}catch(Exception ex){Tell("无法更新最近使用标签："+ex.Message);}}if(mode=="随机模式"){sort="随机顺序";ShuffleRanks();}if(!filtersPinned)Av("Filters",false);UpdateNavSelection();UpdateResults();}
 void ShuffleRanks(){var random=new Random();shuffleRanks=lib.Items.Where(it=>!it.Trash).OrderBy(_=>random.Next()).Select((it,index)=>new{it.Key,index}).ToDictionary(x=>x.Key,x=>(double)x.index,StringComparer.Ordinal);}
 void ResetAll(){
  CancelSmartSearch();
  if(!Flush()||artWorking)return;
  updating=true;Input("Find").Clear();updating=false;
  ClearSmartSearchState();kind=filters[0];key="";orientation="全部方向";hue="";minRating=0;tagFilter="";formatFilter="";MakeFilters();UpdateResults();
 }
}
