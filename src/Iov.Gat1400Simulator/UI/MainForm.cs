using System.Text.Json.Nodes;
using Iov.Gat1400Simulator.Models;
using Iov.Gat1400Simulator.Protocol;
using Iov.Gat1400Simulator.Services;

namespace Iov.Gat1400Simulator.UI;

public sealed class MainForm : Form
{
    private readonly ConfigStore _store = new();
    private readonly AppConfig _config;
    private SimulatorHost? _host;

    private readonly ComboBox _roleBox;
    private readonly TextBox _deviceBox;
    private readonly TextBox _nameBox;
    private readonly TextBox _userBox;
    private readonly TextBox _passwordBox;
    private readonly NumericUpDown _portBox;
    private readonly NumericUpDown _keepaliveBox;
    private readonly CheckBox _digestBox;
    private readonly CheckBox _identifyBox;
    private readonly CheckedListBox _nicList;
    private readonly ListView _peerList;
    private readonly TextBox _peerName;
    private readonly TextBox _peerHost;
    private readonly NumericUpDown _peerPort;
    private readonly TextBox _peerDevice;
    private readonly TextBox _peerUser;
    private readonly TextBox _peerPassword;
    private readonly CheckBox _peerEnabled;
    private readonly ComboBox _commandBox;
    private readonly DataGridView _fieldGrid;
    private readonly TextBox _jsonBox;
    private readonly TextBox _logBox;
    private readonly Label _statsLabel;
    private readonly Button _startButton;
    private readonly Button _stopButton;

    private bool _suppress;
    private bool _forceClose;

    public MainForm()
    {
        _config = _store.Load();
        if (_config.Peers.Count == 0)
        {
            _config.Peers.AddRange(ConfigStore.CreateDefault().Peers);
        }

        Text = "IOV GAT1400 协议模拟器";
        Width = 1280;
        Height = 820;
        MinimumSize = new Size(1100, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            Padding = new Padding(8)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));

        var left = BuildLeft(out _roleBox, out _deviceBox, out _nameBox, out _userBox, out _passwordBox,
            out _portBox, out _keepaliveBox, out _digestBox, out _identifyBox, out _nicList,
            out _startButton, out _stopButton);
        var mid = BuildPeers(out _peerList, out _peerName, out _peerHost, out _peerPort,
            out _peerDevice, out _peerUser, out _peerPassword, out _peerEnabled);
        var right = BuildCommands(out _commandBox, out _fieldGrid, out _jsonBox, out _statsLabel);

        _logBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(30, 30, 30),
            ForeColor = Color.Gainsboro
        };
        var logHost = new GroupBox { Text = "运行日志", Dock = DockStyle.Fill, Padding = new Padding(8) };
        logHost.Controls.Add(_logBox);

        root.Controls.Add(left, 0, 0);
        root.Controls.Add(mid, 1, 0);
        root.Controls.Add(right, 2, 0);
        root.SetColumnSpan(logHost, 3);
        root.Controls.Add(logHost, 0, 1);
        Controls.Add(root);

        BindEvents();
        Load += (_, _) =>
        {
            LoadToUi();
            Log("配置文件: " + _store.FilePath);
            Log("协议依据: docs/GAT1400协议_v1.2.docx （VIID HTTP+JSON）");
        };

        FormClosing += async (_, e) =>
        {
            if (_forceClose || _host is not { IsRunning: true })
            {
                SaveFromUi();
                _store.Save(_config);
                return;
            }

            e.Cancel = true;
            await StopAsync().ConfigureAwait(true);
            SaveFromUi();
            _store.Save(_config);
            _forceClose = true;
            Close();
        };
    }

    private Control BuildLeft(
        out ComboBox roleBox, out TextBox deviceBox, out TextBox nameBox, out TextBox userBox,
        out TextBox passwordBox, out NumericUpDown portBox, out NumericUpDown keepaliveBox,
        out CheckBox digestBox, out CheckBox identifyBox, out CheckedListBox nicList,
        out Button startButton, out Button stopButton)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 12, ColumnCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 10; i++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        }

        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        roleBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        roleBox.Items.AddRange(["下级平台（向上级注册/推送）", "上级平台（接收下级接入）"]);
        deviceBox = Field();
        nameBox = Field();
        userBox = Field();
        passwordBox = Field();
        passwordBox.UseSystemPasswordChar = true;
        portBox = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 65535, Value = 8080 };
        keepaliveBox = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 5, Maximum = 3600, Value = 30 };
        digestBox = new CheckBox { Text = "HTTP Digest", Dock = DockStyle.Fill, Checked = true };
        identifyBox = new CheckBox { Text = "要求 User-Identify", Dock = DockStyle.Fill, Checked = true };

        AddRow(panel, 0, "角色", roleBox);
        AddRow(panel, 1, "DeviceID", deviceBox);
        AddRow(panel, 2, "名称", nameBox);
        AddRow(panel, 3, "用户", userBox);
        AddRow(panel, 4, "口令", passwordBox);
        AddRow(panel, 5, "监听端口", portBox);
        AddRow(panel, 6, "保活秒", keepaliveBox);
        panel.Controls.Add(digestBox, 0, 7);
        panel.SetColumnSpan(digestBox, 2);
        panel.Controls.Add(identifyBox, 0, 8);
        panel.SetColumnSpan(identifyBox, 2);

        nicList = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        var nicGroup = new GroupBox { Text = "监听网卡", Dock = DockStyle.Fill, Padding = new Padding(6) };
        nicGroup.Controls.Add(nicList);
        panel.Controls.Add(nicGroup, 0, 10);
        panel.SetColumnSpan(nicGroup, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        startButton = new Button { Text = "启动", Width = 90, Height = 28 };
        stopButton = new Button { Text = "停止", Width = 90, Height = 28, Enabled = false };
        buttons.Controls.Add(startButton);
        buttons.Controls.Add(stopButton);
        panel.Controls.Add(buttons, 0, 11);
        panel.SetColumnSpan(buttons, 2);
        return panel;
    }

    private Control BuildPeers(
        out ListView peerList, out TextBox peerName, out TextBox peerHost, out NumericUpDown peerPort,
        out TextBox peerDevice, out TextBox peerUser, out TextBox peerPassword, out CheckBox peerEnabled)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 9, ColumnCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (var i = 0; i < 7; i++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        }

        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        peerList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false
        };
        peerList.Columns.Add("对端", 120);
        peerList.Columns.Add("地址", 160);
        var listGroup = new GroupBox { Text = "上下级连接（可多个）", Dock = DockStyle.Fill, Padding = new Padding(6) };
        listGroup.Controls.Add(peerList);
        panel.Controls.Add(listGroup, 0, 0);
        panel.SetColumnSpan(listGroup, 2);

        peerName = Field();
        peerHost = Field();
        peerPort = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 65535, Value = 8080 };
        peerDevice = Field();
        peerUser = Field();
        peerPassword = Field();
        peerPassword.UseSystemPasswordChar = true;
        peerEnabled = new CheckBox { Text = "启用", Dock = DockStyle.Fill, Checked = true };
        AddRow(panel, 1, "名称", peerName);
        AddRow(panel, 2, "主机", peerHost);
        AddRow(panel, 3, "端口", peerPort);
        AddRow(panel, 4, "DeviceID", peerDevice);
        AddRow(panel, 5, "用户", peerUser);
        AddRow(panel, 6, "口令", peerPassword);
        panel.Controls.Add(peerEnabled, 1, 7);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var add = new Button { Text = "添加", Width = 70 };
        var remove = new Button { Text = "删除", Width = 70 };
        add.Click += (_, _) => AddPeer();
        remove.Click += (_, _) => RemovePeer();
        buttons.Controls.Add(add);
        buttons.Controls.Add(remove);
        panel.Controls.Add(buttons, 0, 8);
        panel.SetColumnSpan(buttons, 2);
        return panel;
    }

    private Control BuildCommands(
        out ComboBox commandBox, out DataGridView fieldGrid, out TextBox jsonBox, out Label statsLabel)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        commandBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        foreach (var command in ViidCatalog.Commands)
        {
            commandBox.Items.Add(command);
        }

        commandBox.DisplayMember = nameof(ViidCommand.Title);
        var send = new Button { Text = "发送到选中对端", AutoSize = true };
        var sendAll = new Button { Text = "发送到全部对端", AutoSize = true };
        var reload = new Button { Text = "恢复默认字段", AutoSize = true };
        send.Click += async (_, _) => await SendSelected(false).ConfigureAwait(true);
        sendAll.Click += async (_, _) => await SendSelected(true).ConfigureAwait(true);
        reload.Click += (_, _) => ResetCommandJson();
        top.Controls.Add(commandBox);
        top.Controls.Add(send);
        top.Controls.Add(sendAll);
        top.Controls.Add(reload);

        fieldGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };
        fieldGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "path", HeaderText = "协议字段", FillWeight = 45, ReadOnly = true });
        fieldGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "value", HeaderText = "值", FillWeight = 55 });
        var fieldGroup = new GroupBox { Text = "指令协议字段（可改）", Dock = DockStyle.Fill, Padding = new Padding(6) };
        fieldGroup.Controls.Add(fieldGrid);

        jsonBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            Font = new Font("Consolas", 9F),
            WordWrap = false
        };
        var jsonGroup = new GroupBox { Text = "JSON 报文", Dock = DockStyle.Fill, Padding = new Padding(6) };
        jsonGroup.Controls.Add(jsonBox);

        statsLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        panel.Controls.Add(top, 0, 0);
        panel.Controls.Add(fieldGroup, 0, 1);
        panel.Controls.Add(jsonGroup, 0, 2);
        panel.Controls.Add(statsLabel, 0, 3);
        return panel;
    }

    private void BindEvents()
    {
        _startButton.Click += async (_, _) => await StartAsync().ConfigureAwait(true);
        _stopButton.Click += async (_, _) => await StopAsync().ConfigureAwait(true);
        _peerList.SelectedIndexChanged += (_, _) => ShowPeer();
        _peerName.TextChanged += (_, _) => UpdatePeer();
        _peerHost.TextChanged += (_, _) => UpdatePeer();
        _peerPort.ValueChanged += (_, _) => UpdatePeer();
        _peerDevice.TextChanged += (_, _) => UpdatePeer();
        _peerUser.TextChanged += (_, _) => UpdatePeer();
        _peerPassword.TextChanged += (_, _) => UpdatePeer();
        _peerEnabled.CheckedChanged += (_, _) => UpdatePeer();
        _commandBox.SelectedIndexChanged += (_, _) => LoadCommand();
        _fieldGrid.CellEndEdit += (_, _) => GridToJson();
        _jsonBox.Leave += (_, _) => JsonToGrid();
        _roleBox.SelectedIndexChanged += (_, _) =>
        {
            _config.Role = _roleBox.SelectedIndex == 1 ? PlatformRole.Superior : PlatformRole.Subordinate;
        };
    }

    private void LoadToUi()
    {
        _suppress = true;
        _roleBox.SelectedIndex = _config.Role == PlatformRole.Superior ? 1 : 0;
        _deviceBox.Text = _config.DeviceID;
        _nameBox.Text = _config.Name;
        _userBox.Text = _config.UserName;
        _passwordBox.Text = _config.Password;
        _portBox.Value = _config.ListenPort;
        _keepaliveBox.Value = _config.KeepaliveSeconds;
        _digestBox.Checked = _config.EnableDigest;
        _identifyBox.Checked = _config.RequireUserIdentify;

        _nicList.Items.Clear();
        _nicList.Items.Add($"{NetworkDefaults.AllInterfaces}  (全部网卡)",
            _config.ListenAddresses.Contains(NetworkDefaults.AllInterfaces));
        foreach (var nic in NetworkDefaults.GetListenInterfaces())
        {
            var label = $"{nic.IPv4}  {nic.Name}";
            var on = _config.ListenAddresses.Contains(nic.IPv4) ||
                     _config.ListenAddresses.Contains(NetworkDefaults.AllInterfaces);
            _nicList.Items.Add(label, on);
        }

        RefreshPeers();
        if (_commandBox.Items.Count > 0)
        {
            _commandBox.SelectedIndex = 0;
        }

        _suppress = false;
    }

    private void SaveFromUi()
    {
        _config.Role = _roleBox.SelectedIndex == 1 ? PlatformRole.Superior : PlatformRole.Subordinate;
        _config.DeviceID = _deviceBox.Text.Trim();
        _config.Name = _nameBox.Text.Trim();
        _config.UserName = _userBox.Text.Trim();
        _config.Password = _passwordBox.Text;
        _config.ListenPort = (int)_portBox.Value;
        _config.KeepaliveSeconds = (int)_keepaliveBox.Value;
        _config.EnableDigest = _digestBox.Checked;
        _config.RequireUserIdentify = _identifyBox.Checked;
        _config.ListenAddresses = [];
        for (var i = 0; i < _nicList.Items.Count; i++)
        {
            if (!_nicList.GetItemChecked(i))
            {
                continue;
            }

            var text = _nicList.Items[i]!.ToString() ?? "";
            var ip = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            _config.ListenAddresses.Add(ip);
        }

        if (_config.ListenAddresses.Count == 0)
        {
            _config.ListenAddresses.Add(NetworkDefaults.AllInterfaces);
        }

        PersistCommandJson();
    }

    private void RefreshPeers()
    {
        _peerList.Items.Clear();
        foreach (var peer in _config.Peers)
        {
            var item = new ListViewItem(peer.Name) { Tag = peer.Id };
            item.SubItems.Add($"{peer.Host}:{peer.Port}");
            _peerList.Items.Add(item);
        }

        if (_peerList.Items.Count > 0)
        {
            _peerList.Items[0].Selected = true;
        }
    }

    private PeerConfig? SelectedPeer()
    {
        if (_peerList.SelectedItems.Count == 0)
        {
            return null;
        }

        var id = _peerList.SelectedItems[0].Tag as string;
        return _config.Peers.FirstOrDefault(x => x.Id == id);
    }

    private void ShowPeer()
    {
        var peer = SelectedPeer();
        if (peer is null)
        {
            return;
        }

        _suppress = true;
        _peerName.Text = peer.Name;
        _peerHost.Text = peer.Host;
        _peerPort.Value = peer.Port;
        _peerDevice.Text = peer.DeviceID;
        _peerUser.Text = peer.UserName;
        _peerPassword.Text = peer.Password;
        _peerEnabled.Checked = peer.Enabled;
        _suppress = false;
    }

    private void UpdatePeer()
    {
        if (_suppress)
        {
            return;
        }

        var peer = SelectedPeer();
        if (peer is null)
        {
            return;
        }

        peer.Name = _peerName.Text.Trim();
        peer.Host = _peerHost.Text.Trim();
        peer.Port = (int)_peerPort.Value;
        peer.DeviceID = _peerDevice.Text.Trim();
        peer.UserName = _peerUser.Text.Trim();
        peer.Password = _peerPassword.Text;
        peer.Enabled = _peerEnabled.Checked;
        if (_peerList.SelectedItems.Count > 0)
        {
            _peerList.SelectedItems[0].Text = peer.Name;
            _peerList.SelectedItems[0].SubItems[1].Text = $"{peer.Host}:{peer.Port}";
        }
    }

    private void AddPeer()
    {
        var index = _config.Peers.Count + 1;
        _config.Peers.Add(new PeerConfig
        {
            Name = $"对端-{index}",
            Host = "127.0.0.1",
            Port = 8080 + index,
            DeviceID = "33010299011190000" + (253 + index).ToString("D3")
        });
        RefreshPeers();
        _peerList.Items[^1].Selected = true;
    }

    private void RemovePeer()
    {
        var peer = SelectedPeer();
        if (peer is null)
        {
            return;
        }

        _config.Peers.Remove(peer);
        RefreshPeers();
    }

    private ViidCommand? SelectedCommand() => _commandBox.SelectedItem as ViidCommand;

    private void LoadCommand()
    {
        var command = SelectedCommand();
        if (command is null)
        {
            return;
        }

        var json = _config.CommandJson.TryGetValue(command.Key, out var custom)
            ? custom
            : Pretty(command.DefaultJson);
        _jsonBox.Text = json;
        JsonToGrid();
    }

    private void ResetCommandJson()
    {
        var command = SelectedCommand();
        if (command is null)
        {
            return;
        }

        _config.CommandJson.Remove(command.Key);
        LoadCommand();
    }

    private void PersistCommandJson()
    {
        var command = SelectedCommand();
        if (command is null)
        {
            return;
        }

        _config.CommandJson[command.Key] = _jsonBox.Text;
    }

    private void JsonToGrid()
    {
        try
        {
            var node = ViidJson.Parse(string.IsNullOrWhiteSpace(_jsonBox.Text) ? "{}" : _jsonBox.Text);
            var rows = JsonFields.Flatten(node);
            _fieldGrid.Rows.Clear();
            foreach (var (path, value) in rows)
            {
                _fieldGrid.Rows.Add(path, value);
            }
        }
        catch (Exception ex)
        {
            Log("JSON 无效: " + ex.Message);
        }
    }

    private void GridToJson()
    {
        try
        {
            var node = ViidJson.Parse(string.IsNullOrWhiteSpace(_jsonBox.Text) ? "{}" : _jsonBox.Text) ?? new JsonObject();
            foreach (DataGridViewRow row in _fieldGrid.Rows)
            {
                var path = row.Cells[0].Value?.ToString();
                var value = row.Cells[1].Value?.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(path))
                {
                    JsonFields.Set(node, path, value);
                }
            }

            _jsonBox.Text = node.ToJsonString(ViidJson.Options);
            PersistCommandJson();
        }
        catch (Exception ex)
        {
            Log("写回 JSON 失败: " + ex.Message);
        }
    }

    private async Task StartAsync()
    {
        if (_host?.IsRunning == true)
        {
            return;
        }

        SaveFromUi();
        _store.Save(_config);
        _host = new SimulatorHost(_config, Log);
        try
        {
            await _host.StartAsync().ConfigureAwait(true);
            _startButton.Enabled = false;
            _stopButton.Enabled = true;
            RefreshStats();
        }
        catch (Exception ex)
        {
            Log("启动失败: " + ex.Message);
            await _host.DisposeAsync().ConfigureAwait(true);
            _host = null;
        }
    }

    private async Task StopAsync()
    {
        if (_host is null)
        {
            return;
        }

        await _host.StopAsync().ConfigureAwait(true);
        await _host.DisposeAsync().ConfigureAwait(true);
        _host = null;
        _startButton.Enabled = true;
        _stopButton.Enabled = false;
        RefreshStats();
    }

    private async Task SendSelected(bool all)
    {
        SaveFromUi();
        var command = SelectedCommand();
        if (command is null)
        {
            return;
        }

        PersistCommandJson();
        var running = _host;
        if (running is null)
        {
            running = new SimulatorHost(_config, Log);
        }

        var peers = all ? _config.Peers.Where(x => x.Enabled).ToList() : new List<PeerConfig>();
        if (!all)
        {
            var selected = SelectedPeer();
            if (selected is null)
            {
                Log("请先选择一个对端");
                return;
            }

            peers.Add(selected);
        }

        var json = _jsonBox.Text;
        _config.CommandJson[command.Key] = json;
        foreach (var peer in peers)
        {
            try
            {
                json = running.PrepareBody(command, peer);
                var path = command.Path;
                if (path.Contains("{id}", StringComparison.OrdinalIgnoreCase))
                {
                    var id = ViidJson.FindString(ViidJson.Parse(json), "SubscribeID", "DispositionID") ?? "unknown";
                    path = path.Replace("{id}", id, StringComparison.OrdinalIgnoreCase);
                }

                await running.SendRawAsync(peer, command.Method, path, json).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                Log($"发送 {peer.Name} 失败: {ex.Message}");
            }
        }

        RefreshStats();
    }

    private void RefreshStats()
    {
        if (_host is null)
        {
            _statsLabel.Text = "未启动";
            return;
        }

        var counts = _host.Store.Counts();
        _statsLabel.Text = "会话 " + counts["Sessions"] + " | " +
                           string.Join("  ", counts.Where(x => x.Key != "Sessions").Take(8).Select(x => $"{x.Key}:{x.Value}"));
    }

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Log(message));
            return;
        }

        _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        RefreshStats();
    }

    private static TextBox Field() => new() { Dock = DockStyle.Fill };

    private static void AddRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        panel.Controls.Add(control, 1, row);
    }

    private static string Pretty(string json)
    {
        try
        {
            return ViidJson.Parse(json)?.ToJsonString(ViidJson.Options) ?? json;
        }
        catch
        {
            return json;
        }
    }
}
