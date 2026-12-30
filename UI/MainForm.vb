Imports System.IO
Imports System.Windows.Forms

Public Class MainForm
    Inherits Form

    Private ReadOnly _txtFolder As New TextBox()
    Private ReadOnly _numW As New NumericUpDown()
    Private ReadOnly _numH As New NumericUpDown()
    Private ReadOnly _numKB As New NumericUpDown()
    Private ReadOnly _list As New ListView()
    Private ReadOnly _log As New TextBox()
    Private _items As New List(Of ThumbnailItem)

    Public Sub New()
        Text = "サムネイル縮小一括点検工房"
        Width = 900
        Height = 620
        StartPosition = FormStartPosition.CenterScreen

        Dim lblFolder As New Label With {.Text = "対象フォルダ", .Left = 12, .Top = 15, .Width = 80}
        _txtFolder.SetBounds(95, 12, 620, 23)
        Dim btnBrowse As New Button With {.Text = "参照", .Left = 725, .Top = 11, .Width = 70}
        AddHandler btnBrowse.Click, AddressOf OnBrowse

        Dim lblSize As New Label With {.Text = "目標サイズ", .Left = 12, .Top = 48, .Width = 80}
        _numW.SetBounds(95, 45, 80, 23)
        _numW.Minimum = 16 : _numW.Maximum = 8192 : _numW.Value = 1280
        Dim lblX As New Label With {.Text = "x", .Left = 180, .Top = 48, .Width = 15}
        _numH.SetBounds(200, 45, 80, 23)
        _numH.Minimum = 16 : _numH.Maximum = 8192 : _numH.Value = 720
        Dim lblKB As New Label With {.Text = "容量上限(KB)", .Left = 300, .Top = 48, .Width = 90}
        _numKB.SetBounds(395, 45, 80, 23)
        _numKB.Minimum = 10 : _numKB.Maximum = 102400 : _numKB.Value = 500

        Dim btnInspect As New Button With {.Text = "一括点検", .Left = 500, .Top = 44, .Width = 100}
        AddHandler btnInspect.Click, AddressOf OnInspect
        Dim btnResize As New Button With {.Text = "縮小を出力", .Left = 610, .Top = 44, .Width = 100}
        AddHandler btnResize.Click, AddressOf OnResizeClick
        Dim btnCsv As New Button With {.Text = "CSV保存", .Left = 720, .Top = 44, .Width = 90}
        AddHandler btnCsv.Click, AddressOf OnCsv

        _list.SetBounds(12, 80, 860, 380)
        _list.View = View.Details
        _list.FullRowSelect = True
        _list.Columns.Add("ファイル名", 260)
        _list.Columns.Add("幅", 70)
        _list.Columns.Add("高さ", 70)
        _list.Columns.Add("バイト数", 100)
        _list.Columns.Add("判定", 130)
        _list.Columns.Add("詳細", 220)

        _log.SetBounds(12, 470, 860, 100)
        _log.Multiline = True
        _log.ReadOnly = True
        _log.ScrollBars = ScrollBars.Vertical

        Controls.AddRange({lblFolder, _txtFolder, btnBrowse, lblSize, _numW, lblX, _numH,
                           lblKB, _numKB, btnInspect, btnResize, btnCsv, _list, _log})
    End Sub

    Private Function CurrentSettings() As ThumbnailSettings
        Return New ThumbnailSettings With {
            .TargetWidth = CInt(_numW.Value),
            .TargetHeight = CInt(_numH.Value),
            .MaxBytes = CLng(_numKB.Value) * 1024L}
    End Function

    Private Sub OnBrowse(sender As Object, e As EventArgs)
        Using dlg As New FolderBrowserDialog()
            If dlg.ShowDialog() = DialogResult.OK Then _txtFolder.Text = dlg.SelectedPath
        End Using
    End Sub

    Private Sub OnInspect(sender As Object, e As EventArgs)
        Try
            Dim folder = _txtFolder.Text.Trim()
            If Not Directory.Exists(folder) Then
                MessageBox.Show("対象フォルダが存在しません。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            _items = ThumbnailLogic.InspectFolder(folder, CurrentSettings())
            _list.Items.Clear()
            For Each it In _items
                Dim row As New ListViewItem(Path.GetFileName(it.FilePath))
                row.SubItems.Add(it.Width.ToString())
                row.SubItems.Add(it.Height.ToString())
                row.SubItems.Add(it.Bytes.ToString())
                row.SubItems.Add(it.Status)
                row.SubItems.Add(it.Detail)
                _list.Items.Add(row)
            Next
            Dim ng = _items.Where(Function(x) x.Status <> "OK").Count()
            Log($"点検完了: {_items.Count}件 (要対応 {ng}件)")
        Catch ex As Exception
            Log($"点検エラー: {ex.Message}")
        End Try
    End Sub

    Private Sub OnResizeClick(sender As Object, e As EventArgs)
        Try
            If _items.Count = 0 Then
                MessageBox.Show("先に一括点検を実行してください。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            Dim outDir = Path.Combine(_txtFolder.Text.Trim(), "resized")
            Directory.CreateDirectory(outDir)
            Dim settings = CurrentSettings()
            Dim done = 0
            For Each it In _items
                If it.Status = "読込エラー" Then Continue For
                Dim dest = Path.Combine(outDir, Path.GetFileName(it.FilePath))
                ThumbnailLogic.SaveResized(it.FilePath, dest, settings)
                done += 1
            Next
            Dim outItems = ThumbnailLogic.InspectFolder(outDir, settings)
            ThumbnailLogic.WriteReportCsv(outItems, Path.Combine(outDir, "report.csv"))
            Log($"縮小出力完了: {done}件 -> {outDir} (点検CSV: report.csv)")
        Catch ex As Exception
            Log($"縮小エラー: {ex.Message}")
        End Try
    End Sub

    Private Sub OnCsv(sender As Object, e As EventArgs)
        Try
            If _items.Count = 0 Then
                MessageBox.Show("先に一括点検を実行してください。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            Using dlg As New SaveFileDialog()
                dlg.Filter = "CSVファイル|*.csv"
                dlg.FileName = "thumbnail-report.csv"
                If dlg.ShowDialog() = DialogResult.OK Then
                    ThumbnailLogic.WriteReportCsv(_items, dlg.FileName)
                    Log($"CSV保存: {dlg.FileName}")
                End If
            End Using
        Catch ex As Exception
            Log($"CSVエラー: {ex.Message}")
        End Try
    End Sub

    Private Sub Log(msg As String)
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{vbCrLf}")
    End Sub
End Class
