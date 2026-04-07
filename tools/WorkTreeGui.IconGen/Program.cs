using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Runtime.InteropServices;

// 用法：
// dotnet run -- -o <output.ico>

try
{
    var outPath = ParseArgs(args);
    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);

    using var bmp = RenderIconBitmap(256);
    using var icon = IconFromBitmap(bmp);
    WriteIconWithRetry(outPath, icon);

    Console.WriteLine($"Wrote: {outPath}");
    return 0;
}
catch (Exception ex)
{
    var msg = BuildUserMessage(ex);
    Console.Error.WriteLine(msg);
    TryWriteLog(msg);

    // 双击运行时没有控制台，这里给一个可见提示
    try
    {
        System.Windows.Forms.MessageBox.Show(
            msg,
            "WorkTreeGui.IconGen",
            System.Windows.Forms.MessageBoxButtons.OK,
            System.Windows.Forms.MessageBoxIcon.Error);
    }
    catch
    {
        // ignore
    }
    return 1;
}

static string ParseArgs(string[] args)
{
    for (var i = 0; i < args.Length; i++)
    {
        if (args[i] is "-o" or "--output")
        {
            if (i + 1 >= args.Length) break;
            var p = args[i + 1];
            if (!string.IsNullOrWhiteSpace(p)) return Path.GetFullPath(p);
        }
    }

    throw new ArgumentException("Missing -o <output.ico>");
}

static string BuildUserMessage(Exception ex)
{
    var sb = new StringBuilder();
    sb.AppendLine("IconGen 运行失败。");
    sb.AppendLine();
    sb.AppendLine("用法：");
    sb.AppendLine("  WorkTreeGui.IconGen.exe -o <output.ico>");
    sb.AppendLine();
    sb.AppendLine("示例：");
    sb.AppendLine(@"  WorkTreeGui.IconGen.exe -o .\app.ico");
    sb.AppendLine();
    sb.AppendLine("错误：");
    sb.AppendLine(ex.ToString());
    return sb.ToString().TrimEnd();
}

static void TryWriteLog(string text)
{
    try
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WorkTreeGUI");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "icon-gen.log");
        File.AppendAllText(path, $"[{DateTime.Now:O}]\n{text}\n\n");
    }
    catch
    {
        // ignore
    }
}

static void WriteIconWithRetry(string outPath, Icon icon)
{
    var dir = Path.GetDirectoryName(outPath);
    if (!string.IsNullOrWhiteSpace(dir))
    {
        Directory.CreateDirectory(dir);
    }

    // 先写临时文件，避免目标文件被占用时直接失败
    var tmp = outPath + ".tmp";
    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.Read))
    {
        icon.Save(fs);
    }

    // 再替换目标文件；如果被占用，做短暂重试（常见于 explorer/IDE 预览锁住 .ico）
    Exception? last = null;
    for (var attempt = 0; attempt < 12; attempt++)
    {
        try
        {
            if (File.Exists(outPath))
            {
                File.Replace(tmp, outPath, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tmp, outPath);
            }
            return;
        }
        catch (IOException ex)
        {
            last = ex;
            Thread.Sleep(80 + attempt * 80);
        }
    }

    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
    throw new IOException($"写入图标失败（文件可能被占用）：{outPath}", last);
}

static Bitmap RenderIconBitmap(int size)
{
    var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    bmp.SetResolution(96, 96);

    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.Clear(Color.Transparent);

    // Background (rounded rect)
    var bg = ColorTranslator.FromHtml("#1E293B");
    using (var bgBrush = new SolidBrush(bg))
    using (var path = RoundedRect(new RectangleF(0, 0, size, size), size * 0.22f))
    {
        g.FillPath(bgBrush, path);
    }

    // Branch/worktree lines
    using var pen = new Pen(ColorTranslator.FromHtml("#38BDF8"), size * 0.06f)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
    };

    PointF S(float x, float y) => new(size * x, size * y);

    // main trunk and right branch (roughly matches vector icon)
    g.DrawLines(pen, new[]
    {
        S(0.34f, 0.22f),
        S(0.34f, 0.70f),
        S(0.66f, 0.70f),
        S(0.66f, 0.44f),
    });
    g.DrawLine(pen, S(0.34f, 0.48f), S(0.66f, 0.48f));

    // Nodes
    DrawNode(g, S(0.34f, 0.22f), size * 0.075f, "#34D399");
    DrawNode(g, S(0.34f, 0.48f), size * 0.075f, "#22D3EE");
    DrawNode(g, S(0.66f, 0.44f), size * 0.075f, "#A3E635");
    DrawNode(g, S(0.66f, 0.70f), size * 0.075f, "#60A5FA");

    return bmp;
}

static void DrawNode(Graphics g, PointF center, float r, string hex)
{
    var c = ColorTranslator.FromHtml(hex);
    using var brush = new SolidBrush(c);
    g.FillEllipse(brush, center.X - r, center.Y - r, r * 2, r * 2);
}

static GraphicsPath RoundedRect(RectangleF rect, float radius)
{
    var path = new GraphicsPath();
    var d = radius * 2;
    path.AddArc(rect.X, rect.Y, d, d, 180, 90);
    path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
    path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
    path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
    path.CloseFigure();
    return path;
}

static Icon IconFromBitmap(Bitmap bmp)
{
    var hIcon = bmp.GetHicon();
    try
    {
        var icon = Icon.FromHandle(hIcon);
        // clone to detach from handle, so we can destroy it
        return (Icon)icon.Clone();
    }
    finally
    {
        DestroyIcon(hIcon);
    }
}

[DllImport("user32.dll", SetLastError = true)]
static extern bool DestroyIcon(IntPtr hIcon);

