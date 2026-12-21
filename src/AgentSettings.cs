using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed partial class LinkPicker
{
    internal AgentLinks Connections { get; set; }
    private AgentLinks.Change welcome;
    private bool connectionError;
    private string AgentTitle { get { return T("Подключение к агентам","Agent connections"); } }
    private string AgentError { get { return T("Не удалось обновить подключения. Проверьте настройки агентов.",
        "Could not update connections. Check the agent settings."); } }
    private AgentLinks Links { get { return Connections ?? AgentLinks.Current.Value; } }

    private bool HasAgentNotice
    {
        get { return connectionError || (welcome!=null && (welcome.Added.Count!=0 || welcome.Skipped.Count!=0)); }
    }

    private bool ConnectOnLaunch()
    {
        try
        {
            welcome=Links.FirstRun();
            return welcome!=null;
        }
        catch (Exception) { connectionError=true; return false; }
    }

    private void AgentBanner(StackPanel root,Action render)
    {
        var panel=new StackPanel();
        var row=new DockPanel();
        var close=IconButton("HideAgentNotice",T("Закрыть","Close"),Cross,delegate {
            welcome=null; connectionError=false; render();
        });
        close.Width=close.Height=26;
        DockPanel.SetDock(close,Dock.Right);
        row.Children.Add(close);
        var heading=FieldLabel(AgentTitle);
        heading.VerticalAlignment=VerticalAlignment.Center;
        heading.Margin=new Thickness(0);
        row.Children.Add(heading);
        panel.Children.Add(row);
        if (connectionError) panel.Children.Add(Note(AgentError));
        if (welcome!=null && welcome.Added.Count!=0)
        {
            string names=String.Join(", ",welcome.Added.Select(a=>Links.Clients.Single(c=>c.Id==a.Id).Title));
            panel.Children.Add(Note(T("Зарегистрировано","Registered")+" · "+names));
            panel.Children.Add(Note(T("Через MCP агенты могут читать ссылки, выбирать профиль и менять настройки LinkPicker.",
                "Via MCP, agents can read links, choose profiles and change LinkPicker settings.")));
        }
        if (welcome!=null && welcome.Skipped.Count!=0)
            panel.Children.Add(Note(T("Пропущены","Skipped")+" · "+String.Join(", ",welcome.Skipped)));
        if (welcome!=null && welcome.Added.Count!=0)
        {
            var undo=SmallButton("UndoAgents",T("Отменить","Undo"),delegate {
                try
                {
                    connectionError=!Links.Cleanup(welcome,false);
                    if (!connectionError) welcome=null;
                }
                catch (Exception) { connectionError=true; }
                render();
            });
            undo.HorizontalAlignment=HorizontalAlignment.Left;
            panel.Children.Add(undo);
        }
        root.Children.Add(Card(panel));
    }

    private static void WatchConnection(AgentClient client,AgentBinding binding,CheckBox toggle,TextBlock label)
    {
        var refresh=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromSeconds(1) };
        Action update=delegate {
            string text=AgentServer.Connected(binding.Token) ? T("Подключено","Connected") : T("Зарегистрировано","Registered");
            if (label.Text==text) return;
            label.Text=text;
            AutomationProperties.SetName(toggle,client.Title+" · "+text);
        };
        refresh.Tick+=delegate { update(); };
        label.Loaded+=delegate { update(); refresh.Start(); };
        label.Unloaded+=delegate { refresh.Stop(); };
        update();
    }

    private void AgentsPage(DockPanel page)
    {
        var list=ItemsPanel(page);
        var status=Note("");
        status.Name="AgentStatus";
        Action render=null;
        render=delegate {
            list.Children.Clear();
            if (HasAgentNotice) AgentBanner(list,render);
            else
            {
                list.Children.Add(FieldLabel(AgentTitle));
                list.Children.Add(Note(T("Через MCP агенты могут читать ссылки, выбирать профиль и менять настройки LinkPicker.",
                    "Via MCP, agents can read links, choose profiles and change LinkPicker settings.")));
            }
            list.Children.Add(Note(T("Изменения применяются сразу. Может потребоваться перезапуск клиента.",
                "Changes apply immediately. You may need to restart the client.")));
            try
            {
                var state=Links.Load();
                int count=0;
                foreach (var client in Links.Clients)
                {
                    var binding=state.Items.Find(b=>b.Id==client.Id);
                    if (!client.Installed && binding==null) continue;
                    count++;
                    bool enabled=false, conflict=false;
                    try
                    {
                        if (binding!=null) enabled=Links.Managed(client,binding);
                        bool bom;
                        if (!enabled) conflict=client.Edit(client.Read(out bom),Links.Command,
                            new AgentBinding{Token=Guid.NewGuid().ToString("N")},true)==null;
                    }
                    catch (Exception) { conflict=true; }
                    var content=new StackPanel();
                    var title=FieldLabel(client.Title);
                    title.Margin=new Thickness(0);
                    content.Children.Add(title);
                    string note=binding!=null && binding.Revoked ? AgentError :
                        conflict ? T("Настроено отдельно или файл недоступен","Managed separately or file unavailable") :
                        !client.Installed ? T("Клиент не найден","Client not found") : enabled ?
                        T("Зарегистрировано","Registered") : T("Отключено","Disconnected");
                    var label=Note(note);
                    label.Name="AgentState_"+client.Id;
                    label.Margin=new Thickness(0,2,0,0);
                    content.Children.Add(label);
                    var toggle=new CheckBox {Name="Connect_"+client.Id,Content=content,IsChecked=enabled || (binding!=null && conflict),MinHeight=38,
                        IsEnabled=binding!=null || (!conflict && client.Installed),ToolTip=client.FilePath,Foreground=text,
                        HorizontalContentAlignment=HorizontalAlignment.Stretch};
                    AutomationProperties.SetName(toggle,client.Title+" · "+note);
                    if (enabled && client.Installed && !binding.Revoked) WatchConnection(client,binding,toggle,label);
                    StyleSwitch(toggle);
                    toggle.Click+=delegate {
                        try
                        {
                            bool ok=Links.Toggle(client,toggle.IsChecked==true);
                            status.Text=ok ? "" : AgentError;
                            if (ok && welcome!=null) welcome.Added.RemoveAll(x=>x.Id==client.Id);
                        }
                        catch (Exception) { status.Text=AgentError; }
                        render();
                    };
                    list.Children.Add(Card(toggle));
                }
                if (count==0) list.Children.Add(Note(T("Поддерживаемые клиенты не найдены.","No supported clients found.")));
                var controls=new WrapPanel {Margin=new Thickness(0,8,0,0)};
                var all=SmallButton("DisconnectAgents",T("Отключить все","Disconnect all"),delegate {
                    try
                    {
                        bool ok=Links.Cleanup(null,false);
                        status.Text=ok ? "" : AgentError;
                        if (ok) welcome=null;
                    }
                    catch (Exception) {status.Text=AgentError;}
                    render();
                });
                all.IsEnabled=state.Items.Count!=0;
                controls.Children.Add(all);
                list.Children.Add(controls);
                list.Children.Add(status);
                if (Packaged) list.Children.Add(Note(T("Перед удалением через Windows отключите агентов здесь.",
                    "Disconnect agents here before uninstalling through Windows.")));
            }
            catch (Exception) { list.Children.Add(Note(AgentError)); }
        };
        render();
    }
}
