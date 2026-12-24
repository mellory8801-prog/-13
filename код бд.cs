using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

class Note
{
    public long Id;
    public string Title, Body, Modified;
    public override string ToString() { return Title; }
}

// SQLite входит в состав Windows 10 и 11. Строки передаём в UTF-16.
class Database : IDisposable
{
    const string Lib = "winsqlite3.dll";
    const int Row = 100, Done = 101;
    IntPtr db;

    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_open16(string path, out IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int size, out IntPtr stmt, IntPtr tail);
    [DllImport(Lib, CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int sqlite3_bind_text16(IntPtr stmt, int index, string text, int size, IntPtr copy);
    [DllImport(Lib)] static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
    [DllImport(Lib)] static extern long sqlite3_column_int64(IntPtr stmt, int col);
    [DllImport(Lib)] static extern long sqlite3_last_insert_rowid(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);

    public Database(string path)
    {
        try {
            Check(sqlite3_open16(path, out db));
            Execute(@"CREATE TABLE IF NOT EXISTS notes (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                title TEXT NOT NULL, body TEXT NOT NULL, modified TEXT NOT NULL)");
        } catch { Dispose(); throw; }
    }

    void Check(int code)
    {
        if (code != 0) throw new Exception(db == IntPtr.Zero ? "Не удалось открыть базу" :
            Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
    }

    // Значения из полей передаются отдельно от текста SQL.
    void Execute(string sql, params object[] values)
    {
        IntPtr stmt;
        Check(sqlite3_prepare16_v2(db, sql, -1, out stmt, IntPtr.Zero));
        try {
            for (int i = 0; i < values.Length; i++)
                if (values[i] is long)
                    Check(sqlite3_bind_int64(stmt, i+1, (long)values[i]));
                else
                    Check(sqlite3_bind_text16(stmt, i+1, (string)values[i], -1, new IntPtr(-1)));
            int result = sqlite3_step(stmt);
            if (result != Done) Check(result);
        } finally { sqlite3_finalize(stmt); }
    }

    public long Save(long id, string title, string body)
    {
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);
        if (id == 0) {
            Execute("INSERT INTO notes(title,body,modified) VALUES(?,?,?)", title, body, now);
            return sqlite3_last_insert_rowid(db);
        }
        Execute("UPDATE notes SET title=?, body=?, modified=? WHERE id=?", title, body, now, id);
        return id;
    }

    public void Delete(long id) { Execute("DELETE FROM notes WHERE id=?", id); }

    public List<Note> Read()
    {
        var notes = new List<Note>();
        IntPtr stmt;
        Check(sqlite3_prepare16_v2(db, "SELECT id,title,body,modified FROM notes ORDER BY modified DESC,id DESC",
            -1, out stmt, IntPtr.Zero));
        try {
            int result;
            while ((result = sqlite3_step(stmt)) == Row)
                notes.Add(new Note {
                    Id = sqlite3_column_int64(stmt,0),
                    Title = Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)),
                    Body = Marshal.PtrToStringUni(sqlite3_column_text16(stmt,2)),
                    Modified = Marshal.PtrToStringUni(sqlite3_column_text16(stmt,3))
                });
            if (result != Done) Check(result);
        } finally { sqlite3_finalize(stmt); }
        return notes;
    }

    public void Dispose()
    {
        if (db != IntPtr.Zero) sqlite3_close(db);
        db = IntPtr.Zero;
    }
}
