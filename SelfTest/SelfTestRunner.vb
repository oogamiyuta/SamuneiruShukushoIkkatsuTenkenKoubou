Imports System.Drawing
Imports System.IO

Public Module SelfTestRunner

    Private _passed As Integer = 0
    Private _failed As Integer = 0
    Private _lines As New List(Of String)

    Private Sub Check(name As String, cond As Boolean, detail As String)
        If cond Then
            _passed += 1
            _lines.Add($"PASS {name} {detail}")
        Else
            _failed += 1
            _lines.Add($"FAIL {name} {detail}")
        End If
    End Sub

    Public Function Run(outDir As String) As Integer
        Try
            Directory.CreateDirectory(outDir)
            Dim settings As New ThumbnailSettings With {
                .TargetWidth = 1280, .TargetHeight = 720, .MaxBytes = 500L * 1024L}

            ' FitSize: 横長・縦長・収まる場合・拡大しないこと
            Dim s1 = ThumbnailLogic.FitSize(2000, 1000, 1280, 720)
            Check("FitSize横長", s1.Width = 1280 AndAlso s1.Height = 640, $"{s1.Width}x{s1.Height}")
            Dim s2 = ThumbnailLogic.FitSize(800, 1600, 1280, 720)
            Check("FitSize縦長", s2.Width = 360 AndAlso s2.Height = 720, $"{s2.Width}x{s2.Height}")
            Dim s3 = ThumbnailLogic.FitSize(640, 360, 1280, 720)
            Check("FitSize拡大なし", s3.Width = 640 AndAlso s3.Height = 360, $"{s3.Width}x{s3.Height}")
            Dim s4 = ThumbnailLogic.FitSize(1280, 720, 1280, 720)
            Check("FitSize境界", s4.Width = 1280 AndAlso s4.Height = 720, $"{s4.Width}x{s4.Height}")

            ' テスト画像: 2000x1000 PNG (要縮小) と 640x360 PNG (OK)
            Dim bigPath = Path.Combine(outDir, "big.png")
            Using bmp As New Bitmap(2000, 1000)
                Using g = Graphics.FromImage(bmp)
                    g.Clear(Color.DarkBlue)
                    g.FillRectangle(Brushes.Yellow, 100, 100, 500, 300)
                End Using
                bmp.Save(bigPath, Imaging.ImageFormat.Png)
            End Using
            Dim smallPath = Path.Combine(outDir, "small.png")
            Using bmp As New Bitmap(640, 360)
                Using g = Graphics.FromImage(bmp)
                    g.Clear(Color.Green)
                End Using
                bmp.Save(smallPath, Imaging.ImageFormat.Png)
            End Using

            Dim bigItem = ThumbnailLogic.Inspect(bigPath, settings)
            Check("Inspect要縮小", bigItem.Status = "要縮小" AndAlso bigItem.Width = 2000 AndAlso bigItem.Height = 1000, bigItem.Status)
            Dim smallItem = ThumbnailLogic.Inspect(smallPath, settings)
            Check("InspectOK", smallItem.Status = "OK", smallItem.Status)

            ' 容量上限を小さくすると容量超過になる
            Dim tight As New ThumbnailSettings With {.TargetWidth = 1280, .TargetHeight = 720, .MaxBytes = 100}
            Dim tightItem = ThumbnailLogic.Inspect(smallPath, tight)
            Check("Inspect容量超過", tightItem.Status = "容量超過", tightItem.Status)

            ' 縮小出力: 1280x640 になり、再点検でOKになる
            Dim resizedPath = Path.Combine(outDir, "big_resized.png")
            ThumbnailLogic.SaveResized(bigPath, resizedPath, settings)
            Dim resizedItem = ThumbnailLogic.Inspect(resizedPath, settings)
            Check("縮小後寸法", resizedItem.Width = 1280 AndAlso resizedItem.Height = 640, $"{resizedItem.Width}x{resizedItem.Height}")
            Check("縮小後OK", resizedItem.Status = "OK", resizedItem.Status)

            ' JPEG品質調整: ノイズ画像でも容量上限へ寄せる
            Dim jpgPath = Path.Combine(outDir, "noise.jpg")
            Using bmp As New Bitmap(1600, 900)
                Dim rnd As New Random(42)
                For x = 0 To bmp.Width - 1 Step 4
                    For y = 0 To bmp.Height - 1 Step 4
                        bmp.SetPixel(x, y, Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256)))
                    Next
                Next
                bmp.Save(jpgPath, Imaging.ImageFormat.Jpeg)
            End Using
            Dim jpgSettings As New ThumbnailSettings With {.TargetWidth = 1280, .TargetHeight = 720, .MaxBytes = 300L * 1024L}
            Dim jpgOut = Path.Combine(outDir, "noise_resized.jpg")
            ThumbnailLogic.SaveResized(jpgPath, jpgOut, jpgSettings)
            Dim jpgItem = ThumbnailLogic.Inspect(jpgOut, jpgSettings)
            Check("JPEG縮小後寸法", jpgItem.Width <= 1280 AndAlso jpgItem.Height <= 720, $"{jpgItem.Width}x{jpgItem.Height}")
            Check("JPEG容量上限内", jpgItem.Bytes <= jpgSettings.MaxBytes, $"{jpgItem.Bytes} bytes")

            ' フォルダ一括点検とCSV
            Dim items = ThumbnailLogic.InspectFolder(outDir, settings)
            Check("一括点検件数", items.Count >= 4, $"{items.Count}件")
            Dim csvPath = Path.Combine(outDir, "report.csv")
            ThumbnailLogic.WriteReportCsv(items, csvPath)
            Dim csv = File.ReadAllText(csvPath)
            Check("CSV見出しと行", csv.Contains("ファイル名,幅,高さ") AndAlso csv.Contains("big.png"), $"{New FileInfo(csvPath).Length} bytes")

            ' 対応拡張子判定
            Check("拡張子判定", ThumbnailLogic.IsSupported("a.JPG") AndAlso Not ThumbnailLogic.IsSupported("a.txt"), "")

            _lines.Add($"SelfTest: {_passed}/{_passed + _failed} PASS")
            File.WriteAllLines(Path.Combine(outDir, "selftest-result.txt"), _lines)
            For Each l In _lines
                Console.WriteLine(l)
            Next
            Return If(_failed = 0, 0, 1)
        Catch ex As Exception
            Console.WriteLine($"SelfTest例外: {ex}")
            Return 1
        End Try
    End Function
End Module
