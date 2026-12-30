Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO

' サムネイルの点検・縮小のコアロジック (GUI非依存)。
' 役割分担 (loop365重複監査): 画像一括工房はリサイズ・形式変換の実行側。
' 本ツールは「指定サイズ・容量へそろっているかの点検一覧」と「不足分の縮小出力」を担う。
Public Class ThumbnailSettings
    Public Property TargetWidth As Integer = 1280
    Public Property TargetHeight As Integer = 720
    Public Property MaxBytes As Long = 500L * 1024L
End Class

Public Class ThumbnailItem
    Public Property FilePath As String
    Public Property Width As Integer
    Public Property Height As Integer
    Public Property Bytes As Long
    Public Property Status As String   ' OK / 要縮小 / 容量超過 / 要縮小+容量超過 / 読込エラー
    Public Property Detail As String
End Class

Public Module ThumbnailLogic

    Public ReadOnly SupportedExtensions As String() = {".jpg", ".jpeg", ".png", ".bmp", ".gif"}

    Public Function IsSupported(path As String) As Boolean
        Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
        Return SupportedExtensions.Contains(ext)
    End Function

    Public Function ListImages(folder As String) As List(Of String)
        Dim result As New List(Of String)
        If Not Directory.Exists(folder) Then Return result
        For Each f In Directory.GetFiles(folder)
            If IsSupported(f) Then result.Add(f)
        Next
        result.Sort()
        Return result
    End Function

    ' 収まるサイズをアスペクト比維持で計算する (拡大はしない)。
    Public Function FitSize(srcW As Integer, srcH As Integer, maxW As Integer, maxH As Integer) As Size
        If srcW <= maxW AndAlso srcH <= maxH Then Return New Size(srcW, srcH)
        Dim scale = Math.Min(maxW / srcW, maxH / srcH)
        Dim w = Math.Max(1, CInt(Math.Floor(srcW * scale)))
        Dim h = Math.Max(1, CInt(Math.Floor(srcH * scale)))
        Return New Size(w, h)
    End Function

    Public Function Inspect(path As String, settings As ThumbnailSettings) As ThumbnailItem
        Dim item As New ThumbnailItem With {.FilePath = path}
        Try
            Dim fi As New FileInfo(path)
            item.Bytes = fi.Length
            Using img = Image.FromFile(path)
                item.Width = img.Width
                item.Height = img.Height
            End Using
            Dim needResize = item.Width > settings.TargetWidth OrElse item.Height > settings.TargetHeight
            Dim overBytes = item.Bytes > settings.MaxBytes
            If needResize AndAlso overBytes Then
                item.Status = "要縮小+容量超過"
            ElseIf needResize Then
                item.Status = "要縮小"
            ElseIf overBytes Then
                item.Status = "容量超過"
            Else
                item.Status = "OK"
            End If
            item.Detail = $"{item.Width}x{item.Height}, {item.Bytes} bytes"
        Catch ex As Exception
            item.Status = "読込エラー"
            item.Detail = ex.Message
        End Try
        Return item
    End Function

    Public Function InspectFolder(folder As String, settings As ThumbnailSettings) As List(Of ThumbnailItem)
        Dim items As New List(Of ThumbnailItem)
        For Each f In ListImages(folder)
            items.Add(Inspect(f, settings))
        Next
        Return items
    End Function

    ' 縮小版を出力先へ保存する。JPEGは容量上限に収まるよう品質を段階的に下げる。
    ' 戻り値: 出力ファイルパス。
    Public Function SaveResized(srcPath As String, destPath As String, settings As ThumbnailSettings) As String
        Using src = Image.FromFile(srcPath)
            Dim size = FitSize(src.Width, src.Height, settings.TargetWidth, settings.TargetHeight)
            Using bmp As New Bitmap(size.Width, size.Height)
                Using g = Graphics.FromImage(bmp)
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic
                    g.DrawImage(src, 0, 0, size.Width, size.Height)
                End Using
                Dim ext = System.IO.Path.GetExtension(destPath).ToLowerInvariant()
                If ext = ".jpg" OrElse ext = ".jpeg" Then
                    SaveJpegWithLimit(bmp, destPath, settings.MaxBytes)
                ElseIf ext = ".png" Then
                    bmp.Save(destPath, ImageFormat.Png)
                ElseIf ext = ".bmp" Then
                    bmp.Save(destPath, ImageFormat.Bmp)
                ElseIf ext = ".gif" Then
                    bmp.Save(destPath, ImageFormat.Gif)
                Else
                    bmp.Save(destPath, ImageFormat.Png)
                End If
            End Using
        End Using
        Return destPath
    End Function

    Private Sub SaveJpegWithLimit(bmp As Bitmap, destPath As String, maxBytes As Long)
        Dim codec = ImageCodecInfo.GetImageEncoders().First(Function(c) c.FormatID = ImageFormat.Jpeg.Guid)
        Dim quality As Long = 90
        Do
            Using params As New EncoderParameters(1)
                params.Param(0) = New EncoderParameter(Encoder.Quality, quality)
                bmp.Save(destPath, codec, params)
            End Using
            If New FileInfo(destPath).Length <= maxBytes OrElse quality <= 30 Then Exit Do
            quality -= 15
        Loop
    End Sub

    ' 点検結果をCSVで書き出す (Excelで開けるようBOM付きUTF-8)。
    Public Function WriteReportCsv(items As List(Of ThumbnailItem), csvPath As String) As String
        Using sw As New StreamWriter(csvPath, False, New System.Text.UTF8Encoding(True))
            sw.WriteLine("ファイル名,幅,高さ,バイト数,判定,詳細")
            For Each it In items
                sw.WriteLine(String.Join(",",
                    CsvEscape(System.IO.Path.GetFileName(it.FilePath)),
                    it.Width.ToString(), it.Height.ToString(), it.Bytes.ToString(),
                    CsvEscape(it.Status), CsvEscape(it.Detail)))
            Next
        End Using
        Return csvPath
    End Function

    Private Function CsvEscape(s As String) As String
        If s Is Nothing Then Return ""
        If s.Contains(",") OrElse s.Contains("""") OrElse s.Contains(vbLf) Then
            Return """" & s.Replace("""", """""") & """"
        End If
        Return s
    End Function
End Module
