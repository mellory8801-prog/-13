using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class Notebook : Form
{
    readonly Database db;
    readonly ListBox list = new ListBox();
    readonly TextBox title = new TextBox(), body = new TextBox();
    readonly Label status;
    readonly Button remove, save;
    Note current;
    bool loading;
    static readonly Color Ink = Color.FromArgb(29,48,64), Green = Color.FromArgb(0,108,94);
    const AnchorStyles LeftTop = AnchorStyles.Left | AnchorStyles.Top;
    const AnchorStyles Wide = LeftTop | AnchorStyles.Right;
    const AnchorStyles BottomLeft = AnchorStyles.Bottom | AnchorStyles.Left;

    T Place<T>(T control, int x, int y, int w, int h, AnchorStyles anchor) where T : Control
    {
        control.SetBounds(x,y,w,h);
        Controls.Add(control);
        control.Anchor = anchor;
        return control;
    }

    Label Caption(string text, int x, int y, int w, float size)
    {
        return Place(new Label { Text=text, Font=new Font("Segoe UI",size,FontStyle.Bold),
            TextAlign=ContentAlignment.MiddleLeft },x,y,w,40,LeftTop);
    }

    Button ActionButton(string text, int x, int y, Color background, Color foreground, AnchorStyles anchor)
    {
        var b = new Button { Text=text, FlatStyle=FlatStyle.Flat, BackColor=background,
            ForeColor=foreground, Cursor=Cursors.Hand, Font=new Font("Segoe UI",10,FontStyle.Bold) };
        b.FlatAppearance.BorderSize=0;
        return Place(b,x,y,156,42,anchor);
    }

    public Notebook(Database database)
    {
        db=database;
        Text="Записная книжка";
        StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",11);
        ForeColor=Ink;
        BackColor=Color.FromArgb(243,246,248);
        ClientSize=new Size(930,590);
        MinimumSize=new Size(790,480);

        Caption("Мои заметки",24,16,254,17);
        var create=ActionButton("+  Новая заметка",24,68,Ink,Color.White,LeftTop);
        create.Width=254;
        list.BorderStyle=BorderStyle.None;
        list.IntegralHeight=false;
        list.DrawMode=DrawMode.OwnerDrawFixed;
        list.ItemHeight=60;
        list.DrawItem+=DrawNote;
        Place(list,24,128,254,438,LeftTop | AnchorStyles.Bottom);

        Caption("Заголовок",308,20,250,11);
        title.Font=new Font("Segoe UI",15);
        title.BorderStyle=BorderStyle.FixedSingle;
        Place(title,308,68,598,42,Wide);
        Caption("Текст заметки",308,113,250,11);
        body.Multiline=true;
        body.AcceptsReturn=true;
        body.ScrollBars=ScrollBars.Vertical;
        body.BorderStyle=BorderStyle.FixedSingle;
        body.MaxLength=0;
        Place(body,308,157,598,346,Wide | AnchorStyles.Bottom);
        save=ActionButton("Сохранить",308,524,Green,Color.White,BottomLeft);
        remove=ActionButton("Удалить",476,524,Color.FromArgb(250,229,229),Color.Maroon,BottomLeft);
        status=Place(new Label { TextAlign=ContentAlignment.MiddleRight, ForeColor=Green,
            Font=new Font("Segoe UI",9) },638,524,268,42,BottomLeft | AnchorStyles.Right);

        create.Click+=delegate { if (CanLeave()) { SelectNote(null); title.Focus(); } };
        save.Click+=delegate { SaveNote(); };
        remove.Click+=delegate { DeleteNote(); };
        title.TextChanged+=Changed;
        body.TextChanged+=Changed;
        list.SelectedIndexChanged+=delegate {
            if (loading) return;
            Note next=list.SelectedItem as Note;
            if (CanLeave()) SelectNote(next); else SelectNote(current, true);
        };
        FormClosing+=delegate(object sender, FormClosingEventArgs e) { e.Cancel=!CanLeave(); };
        KeyPreview=true;
        KeyDown+=delegate(object sender, KeyEventArgs e) {
            if (e.Control && e.KeyCode==Keys.S) { e.SuppressKeyPress=true; SaveNote(); }
            if (e.Control && e.KeyCode==Keys.N) { e.SuppressKeyPress=true; create.PerformClick(); }
        };
        Reload(0);
        ActiveControl=title;
    }

    void DrawNote(object sender, DrawItemEventArgs e)
    {
        if (e.Index<0) return;
        Note n=(Note)list.Items[e.Index];
        Rectangle r=e.Bounds;
        bool selected=(e.State & DrawItemState.Selected)!=0;
        using (var brush=new SolidBrush(selected ? Color.FromArgb(210,240,234) : Color.White))
            e.Graphics.FillRectangle(brush,r);
        var flags=TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(e.Graphics,n.Title,Font,new Rectangle(10,r.Y+6,r.Width-18,25),Ink,flags);
        string date=DateTime.Parse(n.Modified,System.Globalization.CultureInfo.InvariantCulture).ToString("dd.MM.yyyy   HH:mm");
        TextRenderer.DrawText(e.Graphics,date,status.Font,new Rectangle(11,r.Y+32,r.Width-18,22),Green,flags);
        e.Graphics.DrawLine(Pens.WhiteSmoke,0,r.Bottom-1,r.Width,r.Bottom-1);
    }

    // При отмене перехода сохраняем набранный текст в полях.
    void SelectNote(Note note, bool keepIfSame=false)
    {
        loading=true;
        list.SelectedIndex=note==null ? -1 : list.Items.IndexOf(note);
        if (!keepIfSame || note!=current) {
            current=note;
            title.Text=note==null ? "" : note.Title;
            body.Text=note==null ? "" : note.Body;
            remove.Enabled=note!=null;
            Changed(null,EventArgs.Empty);
        }
        loading=false;
    }

    void Reload(long id)
    {
        var notes=db.Read();
        loading=true;
        list.Items.Clear();
        list.Items.AddRange(notes.ToArray());
        SelectNote(notes.Find(n=>n.Id==id));
    }

    void Changed(object sender, EventArgs e)
    {
        bool dirty=title.Text!=(current==null ? "" : current.Title) ||
                   body.Text!=(current==null ? "" : current.Body);
        save.Enabled=dirty;
        status.Text=dirty ? "Есть несохранённые изменения" : current==null ? "Новая заметка" : "Сохранено";
    }

    bool CanLeave()
    {
        return !save.Enabled || MessageBox.Show(this,"Отменить несохранённые изменения?",
            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }

    void SaveNote()
    {
        if (!save.Enabled) return;
        if (string.IsNullOrWhiteSpace(title.Text)) {
            MessageBox.Show(this,"Введите заголовок заметки.",Text);
            title.Focus();
            return;
        }
        try { Reload(db.Save(current==null ? 0 : current.Id,title.Text.Trim(),body.Text)); }
        catch (Exception ex) { MessageBox.Show(this,"Ошибка сохранения. " + ex.Message,Text); }
    }

    void DeleteNote()
    {
        if (current==null || MessageBox.Show(this,"Удалить заметку «"+current.Title+"» вместе со всеми изменениями?",
            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        try { db.Delete(current.Id); Reload(0); }
        catch (Exception ex) { MessageBox.Show(this,"Ошибка удаления. " + ex.Message,Text); }
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StudyNotebook");
            Directory.CreateDirectory(folder);
            using (var database=new Database(Path.Combine(folder,"notes.db")))
                Application.Run(new Notebook(database));
        } catch (Exception ex) { MessageBox.Show(ex.Message,"Записная книжка"); }
    }
}

