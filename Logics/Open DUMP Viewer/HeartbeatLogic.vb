Imports System.IO
Imports System.Net.Http
Imports System.Runtime.InteropServices
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json

''' <summary>
''' ライセンス使用状況のハートビート送信ロジック
''' アプリ起動時に1日1回、使用状況をサーバーへ送信する。
''' 個人を特定する情報は送信しない（マシンハッシュはSHA-256で不可逆化）。
''' </summary>
Public Class HeartbeatLogic

    Private Const HeartbeatEndpoint As String = "https://api.odv.dev/licenses/heartbeat"
    Private Const HeartbeatFileName As String = "heartbeat.last"

    ''' <summary>
    ''' ハートビートを送信する（1日1回制限付き、非同期・非ブロッキング）。
    ''' UI スレッドをブロックしないため、エラーは静かに無視する。
    ''' </summary>
    ''' <returns>
    ''' この起動でハートビートを送れた（サーバーが成功を返した）とき True になるタスク。
    ''' 送らなかった（今日は送信済み・ライセンスファイルが無い・使えない）・送れなかったときは False。
    ''' 新しいライセンスファイルの自動取得は、True のときだけ試す。
    ''' </returns>
    Public Shared Function SendIfNeeded() As Task(Of Boolean)
        Try
            Dim appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenDUMPViewer")

            ' 1日1回制限: 最終送信日を確認
            Dim lastFile = Path.Combine(appData, HeartbeatFileName)
            If File.Exists(lastFile) Then
                Dim lastText = File.ReadAllText(lastFile).Trim()
                If lastText = DateTime.UtcNow.ToString("yyyy-MM-dd") Then
                    Return Task.FromResult(False) ' 今日は既に送信済み
                End If
            End If

            ' ライセンス情報を取得
            Dim statusPath = Path.Combine(appData, "license.status")
            If Not File.Exists(statusPath) Then Return Task.FromResult(False)

            ' 署名が正しく、ファイルの期限の日 + GraceDaysAfterFileExpiry 日までなら送る
            ' （期限を過ぎて猶予の内の端末も記録するため。heartbeat は使えるかの判定に使わず、
            '   heartbeat のためにオンライン確認を増やさない）
            Dim licenseKey As String = ""
            Dim holder As String = ""
            If Not LICENSE.TryReadLicenseWithinGrace(statusPath, licenseKey, holder) Then
                Return Task.FromResult(False) ' ライセンスが無効なら送信しない
            End If

            ' バックグラウンドで送信（UIをブロックしない）
            Return Task.Run(Of Boolean)(Function() SendHeartbeatAsync(licenseKey, appData, lastFile))

        Catch
            ' 起動を妨げない
            Return Task.FromResult(False)
        End Try
    End Function

    ''' <summary>
    ''' ハートビートデータを収集しAPIへ送信する
    ''' </summary>
    ''' <returns>サーバーが成功を返したとき True</returns>
    Private Shared Async Function SendHeartbeatAsync(
        licenseKey As String,
        appData As String,
        lastFile As String
    ) As Task(Of Boolean)
        Dim sent As Boolean = False
        Try
            Dim machineHash = GetMachineHash()
            Dim isDomainJoined = CheckDomainJoined()
            Dim osVersion = RuntimeInformation.OSDescription
            Dim asm = Reflection.Assembly.GetExecutingAssembly()
            Dim ver = asm.GetName().Version
            Dim appVersion = $"{ver.Major}.{ver.Minor}.{ver.Build}"

            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Open-DUMP-Viewer")
                client.Timeout = TimeSpan.FromSeconds(10)

                Dim payload As New Dictionary(Of String, Object) From {
                    {"license_key", licenseKey},
                    {"machine_hash", machineHash},
                    {"is_domain_joined", isDomainJoined},
                    {"os_version", osVersion},
                    {"app_version", appVersion}
                }

                Dim jsonContent As New StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json"
                )

                Dim response = Await client.PostAsync(HeartbeatEndpoint, jsonContent)

                If response.IsSuccessStatusCode Then
                    sent = True
                    ' 送信成功 → 最終送信日を記録
                    Directory.CreateDirectory(appData)
                    File.WriteAllText(lastFile, DateTime.UtcNow.ToString("yyyy-MM-dd"))
                End If
            End Using

        Catch
            ' ネットワークエラー等は静かに無視（次回起動時にリトライ）
        End Try
        Return sent
    End Function

#Region "端末の印"
    ''' <summary>
    ''' 端末の印を書くフォルダーの名前（%LOCALAPPDATA% 配下。Oracle Client の自動セットアップと同じフォルダー）
    ''' </summary>
    Private Const LocalDataFolderName As String = "Open_DUMP_Viewer"

    ''' <summary>
    ''' 端末の印を書くファイルの名前（中身は印の 64 字だけ）
    ''' </summary>
    Private Const MachineIdFileName As String = "machine-id"

    ''' <summary>
    ''' 印のファイルとして読む大きさの上限（バイト）。これより大きいファイルは形が違うとみなす
    ''' </summary>
    Private Const MaxMachineIdFileBytes As Long = 1024

    Private Shared ReadOnly _machineHashLock As New Object()

    ''' <summary>
    ''' この起動で取り出した端末の印（1 つの起動の中では、1 度取り出した印を覚えて使う）
    ''' </summary>
    Private Shared _machineHash As String

    ''' <summary>
    ''' 端末の印（machine_hash。SHA-256 の 64 字の小文字の 16 進）を返す。
    ''' heartbeat と、新しいライセンスファイルの自動取得（/licenses/refresh）の両方がこれを使う。
    '''
    ''' なぜ手元に書くか（2026-12-20 の決め）: 印は OS の説明の字（版の番号を含む）からも作るので、
    ''' Windows の大きな更新で字が変わると、同じ PC が別の端末として数えられる（ライセンスの席が埋まり、
    ''' 新しいライセンスファイルを自動で取れなくなる）。そこで、初めに今の作り方（ComputeMachineHash）で
    ''' 作った印を手元のファイル（%LOCALAPPDATA%\Open_DUMP_Viewer\machine-id）に書き、以後はそれを使う。
    ''' Windows の大きな更新でも、アプリの版の替わり目でも変わらない。
    ''' ファイルはローミングしない %LOCALAPPDATA% に置く（%APPDATA% に置くと、ドメインのローミング
    ''' プロファイルでほかの PC に同じ印が写るため）。
    ''' ファイルを消すと、次の起動で今の作り方に戻る（作り直した印を書く。OS の説明の字などが
    ''' 前と同じなら、前と同じ印になる）。
    ''' </summary>
    Public Shared Function GetMachineHash() As String
        SyncLock _machineHashLock
            If _machineHash Is Nothing Then
                _machineHash = LoadOrCreateMachineHash(GetMachineIdPath())
            End If
            Return _machineHash
        End SyncLock
    End Function

    ''' <summary>
    ''' 手元のファイルに印があり、64 字の小文字の 16 進ならそれを返す。
    ''' 無い・読めない・形が違うときは今の作り方（ComputeMachineHash）で作り、ファイルに書いてから返す
    ''' （書けなくても、作った印を返す。書けなかったことはログに 1 行出す。印の字はログに出さない）。
    ''' 今の作り方で作れずに乱数の印になったときは、ファイルに書かない（次の起動でまた今の作り方を試す）。
    ''' </summary>
    ''' <param name="idPath">印のファイルのパス（Nothing・空なら読まず、書かない）</param>
    Friend Shared Function LoadOrCreateMachineHash(idPath As String) As String
        Dim stored = TryReadMachineHash(idPath)
        If stored IsNot Nothing Then Return stored

        Dim isRandom As Boolean
        Dim hash = ComputeMachineHash(isRandom)
        If isRandom Then Return hash

        Dim failure = TryWriteMachineHash(idPath, hash)
        If failure IsNot Nothing Then
            Trace.WriteLine("端末の印を手元のファイルに書けませんでした（" & failure & "）", "Heartbeat")
        End If
        Return hash
    End Function

    ''' <summary>
    ''' 64 字の小文字の 16 進（端末の印の形）かを返す
    ''' </summary>
    Friend Shared Function IsMachineHashText(value As String) As Boolean
        If value Is Nothing OrElse value.Length <> 64 Then Return False
        For Each c In value
            If Not ((c >= "0"c AndAlso c <= "9"c) OrElse (c >= "a"c AndAlso c <= "f"c)) Then Return False
        Next
        Return True
    End Function

    ''' <summary>
    ''' 印のファイルのパス（%LOCALAPPDATA%\Open_DUMP_Viewer\machine-id）。フォルダーが取れなければ Nothing
    ''' </summary>
    Private Shared Function GetMachineIdPath() As String
        Try
            Dim localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            If String.IsNullOrEmpty(localAppData) Then Return Nothing
            Return Path.Combine(localAppData, LocalDataFolderName, MachineIdFileName)
        Catch
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' 印のファイルを読む（前後の空白・改行は落とす）。無い・読めない・形が違うときは Nothing
    ''' </summary>
    Private Shared Function TryReadMachineHash(idPath As String) As String
        If String.IsNullOrEmpty(idPath) Then Return Nothing
        Try
            Dim info As New FileInfo(idPath)
            If Not info.Exists OrElse info.Length > MaxMachineIdFileBytes Then Return Nothing
            Dim text = File.ReadAllText(idPath, Encoding.UTF8).Trim()
            If IsMachineHashText(text) Then Return text
        Catch
            ' 読めない → 今の作り方で作り直す
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' 印をファイルに書く。同じフォルダーに一時のファイルを書いてから置き換える（途中で落ちても壊れた字を残さない）。
    ''' フォルダーが無ければ作る。
    ''' </summary>
    ''' <returns>書けたら Nothing、書けなければわけ（例外の型の名前。パスや印の字は含めない）</returns>
    Private Shared Function TryWriteMachineHash(idPath As String, hash As String) As String
        If String.IsNullOrEmpty(idPath) Then Return "NoLocalApplicationData"
        Dim tempPath As String = Nothing
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(idPath))
            tempPath = idPath & "." & Guid.NewGuid().ToString("N") & ".tmp"
            File.WriteAllText(tempPath, hash, New UTF8Encoding(False))
            File.Move(tempPath, idPath, True)
            tempPath = Nothing
            Return Nothing
        Catch ex As Exception
            Return ex.GetType().Name
        Finally
            If tempPath IsNot Nothing Then
                Try : File.Delete(tempPath) : Catch : End Try
            End If
        End Try
    End Function

    ''' <summary>
    ''' マシン固有のSHA-256ハッシュを生成する（端末の印の今の作り方。GetMachineHash が手元のファイルに無いときだけ呼ぶ）。
    ''' マシン名・プロセッサ数・OSバージョン・ユーザー名から生成。
    ''' 個人を特定できない不可逆ハッシュとなる。
    ''' </summary>
    ''' <param name="isRandom">[out] 作れずに、起動ごとに変わる乱数の印を返したとき True</param>
    Private Shared Function ComputeMachineHash(ByRef isRandom As Boolean) As String
        isRandom = False
        Try
            ' マシン固有情報を結合（個人を特定しない範囲で一意性を確保）
            Dim raw = String.Join("|", {
                Environment.MachineName,
                Environment.UserName,
                Environment.ProcessorCount.ToString(),
                RuntimeInformation.OSDescription,
                Environment.SystemDirectory
            })

            Using sha = SHA256.Create()
                Dim hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw))
                Return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant()
            End Using
        Catch
            ' フォールバック: ランダムハッシュ（再起動ごとに変わるが、送信は可能）
            isRandom = True
            Using sha = SHA256.Create()
                Dim fallback = Guid.NewGuid().ToString()
                Dim hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(fallback))
                Return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant()
            End Using
        End Try
    End Function
#End Region

    ''' <summary>
    ''' マシンがActive Directoryドメインに参加しているか確認する。
    ''' ワークグループ所属の場合はFalse。
    ''' </summary>
    Private Shared Function CheckDomainJoined() As Boolean
        Try
            ' Environment.UserDomainName がマシン名と異なればドメイン参加
            Dim domain = Environment.UserDomainName
            Dim machine = Environment.MachineName
            Return Not String.Equals(domain, machine, StringComparison.OrdinalIgnoreCase)
        Catch
            Return False
        End Try
    End Function

End Class
