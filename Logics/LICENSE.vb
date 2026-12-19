Imports System.Globalization
Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json
Imports System.Threading

''' <summary>
''' 公開鍵暗号方式によるライセンス検証ロジック
''' サーバー発行のフラットJSON形式ライセンスファイルを検証する。
''' 
''' ライセンスファイル形式:
''' {
'''   "license_key": "ODV-XXXX-XXXX-XXXX-XXXX",
'''   "holder": "企業名 or 個人名",
'''   "license_type": "paid" | "free",
'''   "quantity": 10,
'''   "issued_at": "2026-02-23T...",
'''   "expires_at": "2027-02-23T...",
'''   "signature": "Base64署名"
''' }
''' 
''' 署名対象: signatureフィールドを除いたペイロードの JSON.stringify 結果（UTF-8バイト列）
''' </summary>
Public Class LICENSE

#Region "公開鍵定義"
    ''' <summary>
    ''' 公開鍵（PEM形式 — Base64部分のみ）
    ''' </summary>
    Private Shared ReadOnly PublicKeyBase64 As String =
        "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA" &
        "u7Phr86EDhhUuKAqZnOL/W4lkby6NIHhaOhCuqBAmEjm" &
        "0Esna3GpEYIup1guwm69UWHEAf5wJSGgDfSrOYuP3agU" &
        "KXl/uQFOXbg23aDidLaH9gf6uuqhBDtDozHlJaT0uc1Y" &
        "AfQEiD+7RKshqCZd8lwK6Z9fLZ9Ae+pFZsBavACI39UC" &
        "8Kgc7bJthZbDBQlMbCTQP9XI0CBXo+X6D3D71DWNuLyD" &
        "0V90IVG01lch19QSmjKCwWWwgy96D+0+5pV22FIcZwCl" &
        "jTyuI9DNpW9ZhMqXsSz3T73YIZxhEl7CQodgeIqstGYR" &
        "4yZTqOD9hn29ACuX2Tp+N/pIZBgW+M5m5QIDAQAB"
#End Region

#Region "ライセンス検証メイン処理"
    ''' <summary>
    ''' ライセンスファイル（フラットJSON+署名）の署名を検証し、情報を抽出する。
    ''' 有効期限はここでは判定しない（期限が過ぎていても、署名が正しければ True を返す）。
    ''' 使えるかの判定は CheckLicenseFile / DecideLicenseUse で行う。
    ''' </summary>
    ''' <param name="licensePath">ライセンスファイルパス</param>
    ''' <param name="licenseKey">[out] ライセンスキー</param>
    ''' <param name="expiryDate">[out] 有効期限</param>
    ''' <param name="holder">[out] 使用者名（企業名 or 個人名）</param>
    ''' <param name="errMsg">[out] エラー内容</param>
    ''' <returns>署名が正しく、中身を読めた場合True</returns>
    Public Shared Function VerifyLicenseSignature(licensePath As String, ByRef licenseKey As String, ByRef expiryDate As DateTime, ByRef holder As String, ByRef errMsg As String) As Boolean
        licenseKey = "" : expiryDate = Date.MinValue : holder = "" : errMsg = ""
        Try
            Dim jsonText = File.ReadAllText(licensePath, Encoding.UTF8)
            Dim doc = JsonDocument.Parse(jsonText).RootElement

            ' 署名を取得
            Dim sigB64 = doc.GetProperty("signature").GetString()
            Dim sigBytes = Convert.FromBase64String(sigB64)

            ' 署名対象のペイロードを再構築（signatureフィールドを除いたJSON）
            ' Node.js の JSON.stringify({ license_key, holder, license_type, quantity, issued_at, expires_at }) と同一の文字列を生成
            Dim lk = doc.GetProperty("license_key").GetString()
            Dim hd = doc.GetProperty("holder").GetString()
            Dim lt = doc.GetProperty("license_type").GetString()
            Dim qt = doc.GetProperty("quantity").GetInt32()
            Dim ia = doc.GetProperty("issued_at").GetString()
            Dim ea = doc.GetProperty("expires_at").GetString()

            ' JSON.stringify と同じ出力を生成（キー順序を維持、スペースなし）
            Dim payloadJson = "{" &
                """license_key"":""" & EscapeJsonString(lk) & """," &
                """holder"":""" & EscapeJsonString(hd) & """," &
                """license_type"":""" & EscapeJsonString(lt) & """," &
                """quantity"":" & qt.ToString() & "," &
                """issued_at"":""" & EscapeJsonString(ia) & """," &
                """expires_at"":""" & EscapeJsonString(ea) & """}"
            Dim payloadBytes = Encoding.UTF8.GetBytes(payloadJson)

            ' 公開鍵で署名検証（PEM形式）
            Using rsa As RSA = RSA.Create()
                rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKeyBase64), Nothing)
                If Not rsa.VerifyData(payloadBytes, sigBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1) Then
                    errMsg = Loc.S("License_SignatureVerifyFailed") : Return False
                End If
            End Using

            ' 情報を抽出
            licenseKey = lk
            holder = hd

            If Not DateTime.TryParse(ea, expiryDate) Then errMsg = Loc.S("License_ExpiryParseFailed") : Return False
            Return True
        Catch ex As Exception
            errMsg = Loc.SF("License_VerifyError", ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>
    ''' JSON文字列のエスケープ（Node.js JSON.stringify互換）
    ''' </summary>
    Private Shared Function EscapeJsonString(s As String) As String
        If s Is Nothing Then Return ""
        Dim sb As New StringBuilder()
        For Each c In s
            Select Case c
                Case """"c : sb.Append("\""")
                Case "\"c : sb.Append("\\")
                Case ChrW(8) : sb.Append("\b")
                Case ChrW(12) : sb.Append("\f")
                Case ChrW(10) : sb.Append("\n")
                Case ChrW(13) : sb.Append("\r")
                Case ChrW(9) : sb.Append("\t")
                Case Else
                    If Char.IsControl(c) Then
                        sb.Append("\u" & AscW(c).ToString("x4"))
                    Else
                        sb.Append(c)
                    End If
            End Select
        Next
        Return sb.ToString()
    End Function
#End Region

#Region "オンラインライセンス検証"
    ''' <summary>
    ''' ライセンスステータス確認 API。
    ''' ライセンスキーは URL ではなく **リクエストボディ** で送る。
    ''' キーはポータルへのログインと署名済みライセンスファイルの取得ができる
    ''' 実質的な資格情報であり、URL に載せるとアクセスログ・中間プロキシ・
    ''' ブラウザ履歴に平文で残るため。
    ''' </summary>
    Private Const CheckStatusEndpoint As String = "https://api.odv.dev/licenses/check"

    ''' <summary>
    ''' サーバーが「無効」と回答した回数の記録ファイル（%APPDATA%\OpenDUMPViewer 配下）
    ''' </summary>
    Private Const RevokeStateFileName As String = "license.check"

    ''' <summary>
    ''' 失効と確定するまでに必要な「無効」回答の連続回数。
    ''' 1回で確定させるとサーバー側の一時的な不整合でライセンスファイルが削除され、
    ''' 利用者が再取得を強いられるため、起動をまたいで複数回の一致を求める。
    ''' </summary>
    Private Const RevokeConfirmationCount As Integer = 2

    ''' <summary>
    ''' オンライン確認（/licenses/check）の答えの分類
    ''' </summary>
    Public Enum OnlineCheckOutcome
        ''' <summary>
        ''' 判定できない（HTTP 200 以外・通信失敗・タイムアウト・読めない応答）。
        ''' 起動時の確認では「HTTP 200 かつ valid:false」（期限切れとして扱う答えを除く）でも、
        ''' 連続回数が RevokeConfirmationCount に届くまでは ApplyRevokeStrikes がここに替える。
        ''' </summary>
        Unknown = 0
        ''' <summary>使える（HTTP 200 かつ valid:true）</summary>
        Valid
        ''' <summary>
        ''' サーバーが「無効」と答えた（HTTP 200 かつ valid:false）。CheckOnline はこの答えをそのまま返す。
        ''' 起動時の確認では、連続回数が RevokeConfirmationCount に届かない間 ApplyRevokeStrikes が Unknown に替える
        ''' （期限切れとして扱う答えは替えない）。［ライセンス認証］の確認（回数を数えない）では 1 回でここに入る。
        ''' 失効か期限切れかは DecideLicenseUse が決める（IsExpiredAnswer）。
        ''' </summary>
        Revoked
    End Enum

    ''' <summary>
    ''' オンライン確認の結果。起動のたびに問い合わせ、結果を保存して後で使うことはしない。
    ''' </summary>
    Public NotInheritable Class OnlineCheckResult
        ''' <summary>答えの分類</summary>
        Public Property Outcome As OnlineCheckOutcome = OnlineCheckOutcome.Unknown
        ''' <summary>status（Valid と Revoked のときに読む。無い・文字列でないときは Nothing）</summary>
        Public Property Status As String
        ''' <summary>grace_period_ends_at（Valid のときだけ読む。無い・日時として読めないときは Nothing）</summary>
        Public Property GracePeriodEndsAt As DateTime?
        ''' <summary>
        ''' expires_at（Valid のときだけ読む。無い・日時として読めないときは Nothing）。
        ''' 使えるかの判定には使わない（判定は手元のライセンスファイルの期限で行う）。
        ''' 新しいライセンスファイルを自動で取りに行くか（IsNewerFileOnServer）だけに使う。
        ''' </summary>
        Public Property ExpiresAt As DateTime?
    End Class

    ''' <summary>
    ''' サーバーにライセンスキーの有効性を問い合わせ、答えを 3 つに分ける。
    ''' 「無効」回答の連続回数の記録（license.check）には触れない
    ''' （起動時の確認では、この答えを ApplyRevokeStrikes に通してから判定する）。
    '''
    ''' 「HTTP 200 かつ valid:false」はそのまま Revoked とする（失効か期限切れかは DecideLicenseUse が決める）。
    ''' 404・429・5xx・通信失敗はいずれも「判定不能」（Unknown）とする
    ''' （API のルート未登録・プロキシによる遮断・サーバー障害と区別が付かず、
    ''' これらを失効として扱うと API 側の不具合が利用者の締め出しに直結するため）。
    '''
    ''' 旧 GET エンドポイントへのフォールバックは行わない。
    ''' フォールバックするとキーが URL に載り、本改修の意味が無くなるため。
    ''' </summary>
    ''' <param name="licenseKey">検証するライセンスキー</param>
    ''' <returns>答えの分類と、Valid のときは status・grace_period_ends_at・expires_at、Revoked のときは status</returns>
    Public Shared Function CheckOnline(licenseKey As String) As OnlineCheckResult
        Dim result As New OnlineCheckResult()
        Try
            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Open-DUMP-Viewer")
                client.Timeout = TimeSpan.FromSeconds(5)

                Dim payloadJson = "{""license_key"":""" & EscapeJsonString(licenseKey) & """}"
                Using content As New StringContent(payloadJson, Encoding.UTF8, "application/json")
                    Dim task = client.PostAsync(CheckStatusEndpoint, content)
                    task.Wait()
                    Dim response = task.Result

                    ' HTTP 200 以外は判定不能
                    If response.StatusCode <> HttpStatusCode.OK Then Return result

                    Dim bodyTask = response.Content.ReadAsStringAsync()
                    bodyTask.Wait()
                    Using bodyDoc = JsonDocument.Parse(bodyTask.Result)
                        Dim doc = bodyDoc.RootElement
                        If doc.ValueKind <> JsonValueKind.Object Then Return result

                        ' valid プロパティが無い・真偽値でない場合は判定不能
                        Dim validProp As JsonElement
                        If Not doc.TryGetProperty("valid", validProp) Then Return result

                        If validProp.ValueKind = JsonValueKind.True Then
                            result.Outcome = OnlineCheckOutcome.Valid
                            result.Status = ReadOptionalString(doc, "status")
                            result.GracePeriodEndsAt = ReadOptionalDateTime(doc, "grace_period_ends_at")
                            result.ExpiresAt = ReadOptionalDateTime(doc, "expires_at")
                            Return result
                        End If

                        If validProp.ValueKind <> JsonValueKind.False Then Return result

                        ' サーバーが明示的に無効と回答した場合のみ失効へ向かう
                        ' （期限切れとして扱うかは status も見て DecideLicenseUse が決める）
                        result.Outcome = OnlineCheckOutcome.Revoked
                        result.Status = ReadOptionalString(doc, "status")
                        Return result
                    End Using
                End Using
            End Using
        Catch
            ' ネットワークエラー・タイムアウト・読めない応答 → 判定不能
            Return New OnlineCheckResult()
        End Try
    End Function

    ''' <summary>
    ''' 起動時の確認で、オンライン確認の答えを「無効」回答の連続回数の記録（license.check）に当てる。
    '''
    ''' - valid:true（Valid）: それまでの記録を破棄し、そのまま返す。
    ''' - valid:false（Revoked）のうち、期限切れとして扱わない答え（IsExpiredAnswer が False）:
    '''   記録に 1 を足し、連続回数が RevokeConfirmationCount に届けばそのまま、届かなければ判定不能（Unknown）を返す。
    ''' - valid:false のうち、期限切れとして扱う答え（IsExpiredAnswer。ファイルの期限の後か、status が expired）:
    '''   記録に触れず（足しも破棄もしない）、そのまま返す（DecideLicenseUse が Expired にする）。
    '''
    ''' ［ライセンス認証］でファイルを選んだときは呼ばない（記録に触れず、valid:false は 1 回で受けない。
    ''' そのファイルを受けないだけで、登録済みのファイルは消さない。同じファイルを何度選んでも、
    ''' 起動時の失効の確定は進まない）。
    ''' </summary>
    ''' <param name="online">CheckOnline の答え</param>
    ''' <param name="licenseKey">ライセンスキー</param>
    ''' <param name="today">今日（DecideLicenseUse に渡すのと同じ日）</param>
    ''' <param name="fileExpiryDate">ライセンスファイルの期限</param>
    ''' <returns>DecideLicenseUse に渡す答え</returns>
    Private Shared Function ApplyRevokeStrikes(online As OnlineCheckResult, licenseKey As String, today As Date, fileExpiryDate As Date) As OnlineCheckResult
        If online Is Nothing Then Return New OnlineCheckResult()

        If online.Outcome = OnlineCheckOutcome.Valid Then
            ' 有効と確認できたので、それまでの「無効」回答の記録を破棄する
            ResetRevokeStrikes()
            Return online
        End If

        ' 判定不能と、期限切れとして扱う「無効」回答は、記録に触れない（判定と同じ条件で決める）
        If online.Outcome <> OnlineCheckOutcome.Revoked OrElse IsExpiredAnswer(today, fileExpiryDate, online) Then Return online

        If RecordRevokeStrike(licenseKey) >= RevokeConfirmationCount Then Return online
        ' 連続回数に届かない間は判定不能とする
        Return New OnlineCheckResult()
    End Function

    ''' <summary>
    ''' JSON オブジェクトの文字列プロパティを読む（無い・文字列でないときは Nothing）
    ''' </summary>
    Private Shared Function ReadOptionalString(obj As JsonElement, name As String) As String
        Dim prop As JsonElement
        If obj.TryGetProperty(name, prop) AndAlso prop.ValueKind = JsonValueKind.String Then
            Return prop.GetString()
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' JSON オブジェクトの日時プロパティを読む（無い・日時として読めないときは Nothing）。
    ''' 時差付き（例: 末尾 Z）の値は端末の時刻に直す。
    ''' </summary>
    Private Shared Function ReadOptionalDateTime(obj As JsonElement, name As String) As DateTime?
        Dim rawValue = ReadOptionalString(obj, name)
        If String.IsNullOrEmpty(rawValue) Then Return Nothing
        Dim value As DateTime
        If DateTime.TryParse(rawValue, CultureInfo.InvariantCulture, DateTimeStyles.None, value) Then Return value
        Return Nothing
    End Function

    ''' <summary>
    ''' 「無効」回答の記録ファイルのパスを返す
    ''' </summary>
    Private Shared Function RevokeStatePath() As String
        Dim appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenDUMPViewer")
        Return Path.Combine(appData, RevokeStateFileName)
    End Function

    ''' <summary>
    ''' ライセンスキーのSHA-256ハッシュ（記録ファイルにキーそのものを書かないため）
    ''' </summary>
    Private Shared Function KeyFingerprint(licenseKey As String) As String
        Using sha = SHA256.Create()
            Dim hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(If(licenseKey, "")))
            Return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    ''' <summary>
    ''' サーバーからの「無効」回答を記録し、加算後の連続回数を返す。
    ''' 別のライセンスキーの記録は引き継がない。
    ''' 記録できない場合は0を返し、その場では失効を確定させない
    ''' （書き込み不可のプロファイル等で利用者を締め出さないため）。
    ''' </summary>
    Private Shared Function RecordRevokeStrike(licenseKey As String) As Integer
        Dim fingerprint = KeyFingerprint(licenseKey)
        Dim count As Integer = 0
        Try
            Dim statePath = RevokeStatePath()
            If File.Exists(statePath) Then
                Dim parts = File.ReadAllText(statePath).Trim().Split(":"c)
                If parts.Length = 2 AndAlso String.Equals(parts(0), fingerprint, StringComparison.Ordinal) Then
                    Integer.TryParse(parts(1), count)
                End If
            End If
            count += 1
            Directory.CreateDirectory(Path.GetDirectoryName(statePath))
            File.WriteAllText(statePath, fingerprint & ":" & count.ToString())
        Catch
            Return 0
        End Try
        Return count
    End Function

    ''' <summary>
    ''' 「無効」回答の記録を破棄する（有効と確認できたとき）
    ''' </summary>
    Private Shared Sub ResetRevokeStrikes()
        Try
            Dim statePath = RevokeStatePath()
            If File.Exists(statePath) Then File.Delete(statePath)
        Catch
            ' 記録の削除に失敗しても起動を妨げない
        End Try
    End Sub
#End Region

#Region "使えるかの判定"
    ''' <summary>
    ''' ライセンスファイルの期限を過ぎても使い続けられる日数（オンライン確認が「使える」と答えたときだけ）。
    ''' サーバーの支払いの失敗の猶予（設計書 20-15 の 7 日）と同じ値。
    ''' 自動更新の後、新しいライセンスファイルを読み込むまでの間もこの日数の内なら使える。
    ''' 端末に偽のサーバーを立てて「使える」と答えさせても、ファイルの期限からこの日数より後は使えない。
    ''' </summary>
    Public Const GraceDaysAfterFileExpiry As Integer = 7

    ''' <summary>
    ''' 使えるかの判定の答え
    ''' </summary>
    Public Enum LicenseVerdict
        ''' <summary>使える</summary>
        Usable = 0
        ''' <summary>ファイルの署名が違う・読めない</summary>
        InvalidFile
        ''' <summary>サーバーが失効と答えた（起動時は連続回数に届いた。期限切れとして扱う答えを除く）</summary>
        Revoked
        ''' <summary>オンライン確認は「使える」だが、ファイルの期限 + GraceDaysAfterFileExpiry 日を過ぎた（新しいファイルが要る）</summary>
        NewFileRequired
        ''' <summary>
        ''' オンライン確認が判定不能で、ファイルの期限を過ぎた。
        ''' または、サーバーの「無効」の答えを期限切れとして扱った（IsExpiredAnswer）
        ''' </summary>
        Expired
    End Enum

    ''' <summary>
    ''' 使えるかの判定の結果
    ''' </summary>
    Public NotInheritable Class LicenseDecision
        ''' <summary>判定の答え</summary>
        Public Property Verdict As LicenseVerdict
        ''' <summary>使えないときの理由の文（License_VerifyFailed の {0} と、認証失敗の表示に使う）</summary>
        Public Property ErrorMessage As String = ""
        ''' <summary>ライセンスファイルの期限の日</summary>
        Public Property FileExpiryDate As Date
        ''' <summary>オンライン確認が「使える」と答えたときに使える最後の日（期限の日 + GraceDaysAfterFileExpiry 日）</summary>
        Public Property FileUsableUntil As Date
        ''' <summary>支払いを確認できなかった（status が past_due）知らせを出すか</summary>
        Public Property NotifyPaymentPastDue As Boolean
        ''' <summary>
        ''' 支払いの猶予の期限の日（grace_period_ends_at の日と FileUsableUntil の早い方。grace_period_ends_at が無ければ Nothing）
        ''' </summary>
        Public Property PaymentGraceEndsOn As Date?
        ''' <summary>ライセンスファイルの期限が過ぎている（GraceDaysAfterFileExpiry 日の内）知らせを出すか</summary>
        Public Property NotifyFileExpired As Boolean
        ''' <summary>
        ''' サーバーに新しいライセンスファイルがある見込みか（IsNewerFileOnServer。使えるかの判定には関わらない）。
        ''' 起動時の確認でこれが True のときだけ、heartbeat を送った後に TryRefreshLicenseFile を呼ぶ。
        ''' </summary>
        Public Property NewerFileOnServer As Boolean
    End Class

    ''' <summary>
    ''' ライセンスファイルの期限の日から、オンライン確認が「使える」と答えたときに使える最後の日を返す
    ''' （期限の日 + GraceDaysAfterFileExpiry 日）。
    ''' </summary>
    Public Shared Function GetFileUsableUntil(fileExpiryDate As Date) As Date
        Dim expiry = fileExpiryDate.Date
        ' 期限が DateTime の上限に近いときに AddDays があふれないようにする
        If expiry > Date.MaxValue.Date.AddDays(-GraceDaysAfterFileExpiry) Then Return Date.MaxValue.Date
        Return expiry.AddDays(GraceDaysAfterFileExpiry)
    End Function

    ''' <summary>
    ''' 今日がライセンスファイルの期限の日 + GraceDaysAfterFileExpiry 日までかを返す。
    ''' heartbeat の送信と、状態の行の名義の表示に使う（使えるかの判定には使わない）。
    ''' </summary>
    Public Shared Function IsWithinFileGrace(today As Date, fileExpiryDate As Date) As Boolean
        Return today.Date <= GetFileUsableUntil(fileExpiryDate)
    End Function

    ''' <summary>
    ''' サーバーの「無効」の答え（HTTP 200 かつ valid:false）を、失効ではなく期限切れとして扱うかを返す
    ''' （入力だけで答えが決まる。DecideLicenseUse の判定と、起動時に「無効」回答の連続回数を進めるか
    ''' （ApplyRevokeStrikes）の両方で使う）。
    '''
    ''' 次のどちらかのとき True:
    ''' - 今日がライセンスファイルの期限の日を過ぎている
    ''' - 答えの status が expired（大文字と小文字を区別しない。無い・文字列でないときは当たらない）。
    '''   自動更新でないライセンスは、ファイルの期限の日のうちにサーバーの expires_at を過ぎて、この答えになる
    ''' </summary>
    ''' <param name="today">今日（端末の日付）</param>
    ''' <param name="fileExpiryDate">ライセンスファイルの期限</param>
    ''' <param name="online">オンライン確認の結果（Nothing と、valid:false 以外の答えは False）</param>
    Public Shared Function IsExpiredAnswer(today As Date, fileExpiryDate As Date, online As OnlineCheckResult) As Boolean
        If online Is Nothing OrElse online.Outcome <> OnlineCheckOutcome.Revoked Then Return False
        If today.Date > fileExpiryDate.Date Then Return True
        Return String.Equals(online.Status, "expired", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>
    ''' 使えるかを決める（署名が正しいファイルについて。入力だけで答えが決まる）。
    '''
    ''' - 失効 → 使えない（Revoked）。ただし、今日がファイルの期限の日を過ぎているか、status が expired の
    '''   「無効」の答え（IsExpiredAnswer）は、期限切れ（Expired）とする（失効の文と、ファイルを消すかの問いを出さない）
    ''' - 使える → 今日がファイルの期限の日 + GraceDaysAfterFileExpiry 日までなら使える。
    '''   それより後なら使えない（NewFileRequired）
    ''' - 判定不能 → 今日がファイルの期限の日までなら使える。過ぎていれば使えない（Expired）
    '''
    ''' 使えるときの知らせ（オンライン確認が「使える」と答えたときだけ）:
    ''' status が past_due なら支払いの知らせ、今日がファイルの期限の日を過ぎていれば新しいファイルの知らせ。
    ''' 支払いの知らせの日は、猶予の期限の日と FileUsableUntil の早い方（アプリが使わせるのは FileUsableUntil まで）。
    ''' </summary>
    ''' <param name="today">今日（端末の日付）</param>
    ''' <param name="fileExpiryDate">ライセンスファイルの期限</param>
    ''' <param name="online">オンライン確認の結果（Nothing は判定不能とみなす）</param>
    Public Shared Function DecideLicenseUse(today As Date, fileExpiryDate As Date, online As OnlineCheckResult) As LicenseDecision
        Dim decision As New LicenseDecision With {
            .FileExpiryDate = fileExpiryDate.Date,
            .FileUsableUntil = GetFileUsableUntil(fileExpiryDate)
        }
        Dim todayDate = today.Date
        Dim outcome = If(online Is Nothing, OnlineCheckOutcome.Unknown, online.Outcome)

        Select Case outcome
            Case OnlineCheckOutcome.Revoked
                If IsExpiredAnswer(todayDate, decision.FileExpiryDate, online) Then
                    ' 期限が過ぎたファイル・期限切れのライセンスへの「無効」は、失効ではなく期限切れ
                    decision.Verdict = LicenseVerdict.Expired
                Else
                    decision.Verdict = LicenseVerdict.Revoked
                End If

            Case OnlineCheckOutcome.Valid
                If todayDate <= decision.FileUsableUntil Then
                    decision.Verdict = LicenseVerdict.Usable
                    decision.NotifyFileExpired = (todayDate > decision.FileExpiryDate)
                    If String.Equals(online.Status, "past_due", StringComparison.OrdinalIgnoreCase) Then
                        decision.NotifyPaymentPastDue = True
                        If online.GracePeriodEndsAt.HasValue Then
                            ' アプリが使わせるのは FileUsableUntil までなので、それより後の日は知らせない
                            Dim graceEndsOn = online.GracePeriodEndsAt.Value.Date
                            decision.PaymentGraceEndsOn = If(graceEndsOn < decision.FileUsableUntil, graceEndsOn, decision.FileUsableUntil)
                        End If
                    End If
                Else
                    decision.Verdict = LicenseVerdict.NewFileRequired
                End If

            Case Else
                If todayDate <= decision.FileExpiryDate Then
                    decision.Verdict = LicenseVerdict.Usable
                Else
                    decision.Verdict = LicenseVerdict.Expired
                End If
        End Select

        Return decision
    End Function

    ''' <summary>
    ''' ライセンスファイルの署名を確かめ、オンライン確認をして、使えるかを決める
    ''' （起動時の確認と［ライセンス認証］でファイルを選んだときに使う）。
    ''' </summary>
    ''' <param name="licensePath">ライセンスファイルパス</param>
    ''' <param name="countRevokeStrikes">
    ''' 「無効」回答の連続回数を数えるか（起動時の確認は True、［ライセンス認証］でファイルを選んだときは False。
    ''' False のときは valid:false を 1 回で失効の答えとし、そのファイルを受けない。
    ''' どちらでも、期限切れとして扱う「無効」の答え（IsExpiredAnswer）は回数を進めず、期限切れとする）
    ''' </param>
    Public Shared Function CheckLicenseFile(licensePath As String, countRevokeStrikes As Boolean) As LicenseDecision
        Dim licenseKey As String = ""
        Dim expiryDate As DateTime
        Dim holder As String = ""
        Dim errMsg As String = ""
        If Not VerifyLicenseSignature(licensePath, licenseKey, expiryDate, holder, errMsg) Then
            Return New LicenseDecision With {.Verdict = LicenseVerdict.InvalidFile, .ErrorMessage = errMsg}
        End If

        Dim todayDate = DateTime.Now.Date
        Dim online = CheckOnline(licenseKey)
        ' 起動時の確認だけが「無効」回答の連続回数を数える（期限切れとして扱う答えは数えない）
        If countRevokeStrikes Then online = ApplyRevokeStrikes(online, licenseKey, todayDate, expiryDate)
        Dim decision = DecideLicenseUse(todayDate, expiryDate, online)
        decision.ErrorMessage = DescribeVerdict(decision)
        decision.NewerFileOnServer = IsNewerFileOnServer(expiryDate, online)
        Return decision
    End Function

    ''' <summary>
    ''' 署名が正しく、今日がファイルの期限の日 + GraceDaysAfterFileExpiry 日までなら、キーと名義を返す
    ''' （オンライン確認はしない。heartbeat の送信と、状態の行の名義の表示に使う）。
    ''' </summary>
    Public Shared Function TryReadLicenseWithinGrace(licensePath As String, ByRef licenseKey As String, ByRef holder As String) As Boolean
        Dim expiryDate As DateTime
        Dim errMsg As String = ""
        If Not VerifyLicenseSignature(licensePath, licenseKey, expiryDate, holder, errMsg) Then Return False
        Return IsWithinFileGrace(DateTime.Now.Date, expiryDate)
    End Function

    ''' <summary>
    ''' 使えないときの理由の文を返す（使えるときは空）
    ''' </summary>
    Private Shared Function DescribeVerdict(decision As LicenseDecision) As String
        Select Case decision.Verdict
            Case LicenseVerdict.Revoked
                Return Loc.S("License_RevokedByServerNoPrompt")
            Case LicenseVerdict.NewFileRequired
                Return Loc.SF("License_NewFileRequired", FormatShortDate(decision.FileExpiryDate))
            Case LicenseVerdict.Expired
                Return Loc.S("License_Expired")
            Case Else
                Return ""
        End Select
    End Function

    ''' <summary>
    ''' 起動時に出す知らせの文を返す（出すものが無いときは空）。
    ''' 支払いの知らせとファイルの期限の知らせの両方に当たるときは、2 つを 1 つの文に並べる。
    ''' </summary>
    Public Shared Function BuildLicenseNotice(decision As LicenseDecision) As String
        If decision Is Nothing OrElse decision.Verdict <> LicenseVerdict.Usable Then Return ""
        Dim parts As New List(Of String)
        If decision.NotifyPaymentPastDue Then
            If decision.PaymentGraceEndsOn.HasValue Then
                parts.Add(Loc.SF("License_PaymentPastDue", FormatShortDate(decision.PaymentGraceEndsOn.Value)))
            Else
                parts.Add(Loc.S("License_PaymentPastDueNoDate"))
            End If
        End If
        If decision.NotifyFileExpired Then
            parts.Add(Loc.SF("License_FileExpiredInGrace", FormatShortDate(decision.FileExpiryDate), FormatShortDate(decision.FileUsableUntil)))
        End If
        Return String.Join(Environment.NewLine & Environment.NewLine, parts)
    End Function

    ''' <summary>
    ''' 日付を、アプリの表示の言語（Thread.CurrentThread.CurrentUICulture。LocaleManager が決める）の
    ''' 短い日付の形にする（知らせの文の言語と日付の形を合わせる）。
    ''' </summary>
    Private Shared Function FormatShortDate(value As Date) As String
        Try
            Return value.ToString("d", NoticeDateCulture(Thread.CurrentThread.CurrentUICulture))
        Catch
            Return value.ToString("d", CultureInfo.CurrentCulture)
        End Try
    End Function

    ''' <summary>
    ''' 知らせの日付の形に使うカルチャを返す。特定のカルチャ（ja-JP・pt-BR など）はそのまま使い、
    ''' 中立のカルチャ（ja・en など）は CreateSpecificCulture で特定のカルチャ（ja-JP・en-US など）にする。
    ''' 作れないとき（例外・中立か名前の無いカルチャになったとき）は、端末の地域の設定（CurrentCulture）にする。
    ''' </summary>
    Private Shared Function NoticeDateCulture(uiCulture As CultureInfo) As CultureInfo
        Try
            If uiCulture Is Nothing Then Return CultureInfo.CurrentCulture
            If Not uiCulture.IsNeutralCulture AndAlso uiCulture.Name.Length > 0 Then Return uiCulture
            Dim specific = CultureInfo.CreateSpecificCulture(uiCulture.Name)
            If specific Is Nothing OrElse specific.IsNeutralCulture OrElse specific.Name.Length = 0 Then Return CultureInfo.CurrentCulture
            Return specific
        Catch
            Return CultureInfo.CurrentCulture
        End Try
    End Function
#End Region

#Region "新しいライセンスファイルの自動取得"
    ''' <summary>
    ''' 新しいライセンスファイルを取る API（/licenses/check・heartbeat と同じホスト）。
    ''' ライセンスキーは URL ではなくリクエストボディで送る（/licenses/check と同じ理由）。
    ''' </summary>
    Private Const RefreshEndpoint As String = "https://api.odv.dev/licenses/refresh"

    ''' <summary>
    ''' /licenses/refresh が「渡さない」と答えたときの reason の語。ログにはこの語だけを出す
    ''' （ほかの字が来たら unknown_reason と出し、受けた字をそのまま出さない）。
    ''' </summary>
    Private Shared ReadOnly KnownRefreshReasons As String() = {"not_usable", "no_file", "released", "not_seated"}

    ''' <summary>
    ''' サーバーに新しいライセンスファイルがある見込みかを返す（入力だけで決まる）。
    ''' オンライン確認が「使える」（HTTP 200 かつ valid:true）と答え、その expires_at の日が
    ''' 手元のライセンスファイルの期限の日より後のときだけ True。
    ''' 分からない・失効・expires_at が無いか後でないときは False（取りに行かない）。
    ''' </summary>
    ''' <param name="fileExpiryDate">手元のライセンスファイルの期限</param>
    ''' <param name="online">オンライン確認の結果（Nothing は判定不能とみなす）</param>
    Public Shared Function IsNewerFileOnServer(fileExpiryDate As Date, online As OnlineCheckResult) As Boolean
        If online Is Nothing OrElse online.Outcome <> OnlineCheckOutcome.Valid Then Return False
        If Not online.ExpiresAt.HasValue Then Return False
        Return online.ExpiresAt.Value.Date > fileExpiryDate.Date
    End Function

    ''' <summary>
    ''' POST /licenses/refresh で新しいライセンスファイルを取り、確かめがすべて通ったときだけ
    ''' 手元のライセンスファイル（license.status。［ライセンス認証］で読み込んだファイルを置く所）を入れ替える。
    '''
    ''' 起動時の確認で IsNewerFileOnServer が True だった起動の、heartbeat を送った後に 1 回だけ呼ぶ（再試行しない）。
    ''' 網に出て最大 10 秒待つので、UI スレッドで呼ばない。
    ''' どの答えも失効の根拠にしない（「無効」回答の連続回数に触れない。失効は /licenses/check の
    ''' 「HTTP 200 かつ valid:false」だけ）。取らなかったときは何もしない（1 段目の動きのまま）。
    ''' ライセンスキー・ファイルの中身・端末の印はログに出さない。
    ''' </summary>
    ''' <param name="machineHash">端末の印（HeartbeatLogic.GetMachineHash。heartbeat と同じもの）</param>
    ''' <returns>入れ替えたときは新しいファイルの期限の日、ほかは Nothing</returns>
    Public Shared Function TryRefreshLicenseFile(machineHash As String) As Date?
        Try
            Dim statusPath = LicenseStatusPath()
            Dim licenseKey As String = ""
            Dim expiryDate As DateTime
            Dim holder As String = ""
            Dim errMsg As String = ""
            If Not VerifyLicenseSignature(statusPath, licenseKey, expiryDate, holder, errMsg) Then
                TraceRefresh("手元のライセンスファイルを読めないため、取りに行きませんでした")
                Return Nothing
            End If

            Dim body As String = Nothing
            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Open-DUMP-Viewer")
                client.Timeout = TimeSpan.FromSeconds(10)

                ' 本文は license_key と machine_hash だけ
                Dim payloadJson = "{""license_key"":""" & EscapeJsonString(licenseKey) & """," &
                                  """machine_hash"":""" & EscapeJsonString(machineHash) & """}"
                Using content As New StringContent(payloadJson, Encoding.UTF8, "application/json")
                    Using response = client.PostAsync(RefreshEndpoint, content).Result
                        ' 400・404・429・5xx など、HTTP 200 以外は取らない（状態コードだけをログに出す）
                        If response.StatusCode <> HttpStatusCode.OK Then
                            TraceRefresh("新しいライセンスファイルを取りませんでした（HTTP " & CInt(response.StatusCode).ToString() & "）")
                            Return Nothing
                        End If
                        body = response.Content.ReadAsStringAsync().Result
                    End Using
                End Using
            End Using

            Return ApplyRefreshAnswer(body, statusPath, DateTime.Now.Date)
        Catch ex As Exception
            ' 網の誤り・時間切れ（例外の型の名前だけをログに出す）
            TraceRefresh("新しいライセンスファイルを取りませんでした（" & ex.GetBaseException().GetType().Name & "）")
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' /licenses/refresh の HTTP 200 の答えの本文を読み、available が true で license_file が字のときだけ、
    ''' 受けたファイルを確かめて入れ替える（網に出ない）。
    ''' available が false（reason は not_usable・no_file・released・not_seated）・読めない答えは何もしない。
    ''' </summary>
    ''' <param name="body">答えの本文</param>
    ''' <param name="statusPath">手元のライセンスファイル（license.status）のパス</param>
    ''' <param name="today">今日（端末の日付）</param>
    ''' <returns>入れ替えたときは新しいファイルの期限の日、ほかは Nothing</returns>
    Friend Shared Function ApplyRefreshAnswer(body As String, statusPath As String, today As Date) As Date?
        Dim licenseFileText As String = Nothing
        Try
            Using bodyDoc = JsonDocument.Parse(body)
                Dim doc = bodyDoc.RootElement
                Dim availableProp As JsonElement
                If doc.ValueKind <> JsonValueKind.Object OrElse Not doc.TryGetProperty("available", availableProp) Then
                    TraceRefresh("新しいライセンスファイルを取りませんでした（読めない答え）")
                    Return Nothing
                End If
                If availableProp.ValueKind = JsonValueKind.False Then
                    TraceRefresh("新しいライセンスファイルを取りませんでした（" & RefreshReasonWord(ReadOptionalString(doc, "reason")) & "）")
                    Return Nothing
                End If
                If availableProp.ValueKind = JsonValueKind.True Then
                    licenseFileText = ReadOptionalString(doc, "license_file")
                End If
            End Using
        Catch
            TraceRefresh("新しいライセンスファイルを取りませんでした（読めない答え）")
            Return Nothing
        End Try

        If String.IsNullOrEmpty(licenseFileText) Then
            TraceRefresh("新しいライセンスファイルを取りませんでした（読めない答え）")
            Return Nothing
        End If
        Return ReplaceLicenseFile(licenseFileText, statusPath, today)
    End Function

    ''' <summary>
    ''' 受けたライセンスファイルを、手元のファイルと同じフォルダーの一時のファイルに書き、
    ''' (a) 今の署名の確かめ（VerifyLicenseSignature。［ライセンス認証］で読み込むときと同じ署名と読み取り）が通り、
    ''' (b)(c) CheckRefreshedLicense が通ったときだけ、手元のファイルを置き換える
    ''' （途中で落ちても壊れたファイルを残さない）。通らなければ一時のファイルを消して捨てる。
    ''' </summary>
    Private Shared Function ReplaceLicenseFile(licenseFileText As String, statusPath As String, today As Date) As Date?
        Dim tempPath As String = Nothing
        Try
            tempPath = statusPath & "." & Guid.NewGuid().ToString("N") & ".tmp"
            File.WriteAllText(tempPath, licenseFileText, New UTF8Encoding(False))

            ' (a) 署名と読み取り
            Dim newKey As String = ""
            Dim newExpiry As DateTime
            Dim newHolder As String = ""
            Dim errMsg As String = ""
            If Not VerifyLicenseSignature(tempPath, newKey, newExpiry, newHolder, errMsg) Then
                TraceRefresh("受けたライセンスファイルを捨てました（署名か中身の確かめが通らない）")
                Return Nothing
            End If

            ' (b)(c) 置き換える直前の手元のファイルと比べる（取りに行く間に［ライセンス認証］で替わっていても、それと比べる）
            Dim currentKey As String = ""
            Dim currentExpiry As DateTime
            Dim currentHolder As String = ""
            If Not VerifyLicenseSignature(statusPath, currentKey, currentExpiry, currentHolder, errMsg) Then
                TraceRefresh("受けたライセンスファイルを捨てました（手元のライセンスファイルを読めない）")
                Return Nothing
            End If
            Dim rejectReason = CheckRefreshedLicense(today, currentKey, currentExpiry, newKey, newExpiry)
            If rejectReason IsNot Nothing Then
                TraceRefresh("受けたライセンスファイルを捨てました（" & rejectReason & "）")
                Return Nothing
            End If

            File.Move(tempPath, statusPath, True)
            tempPath = Nothing
            TraceRefresh("新しいライセンスファイルを自動で取得し、入れ替えました")
            Return newExpiry.Date
        Catch ex As Exception
            TraceRefresh("受けたライセンスファイルを捨てました（" & ex.GetType().Name & "）")
            Return Nothing
        Finally
            If tempPath IsNot Nothing Then
                Try : File.Delete(tempPath) : Catch : End Try
            End If
        End Try
    End Function

    ''' <summary>
    ''' サーバーから受けたライセンスファイル（署名は確かめ済み）で手元のファイルを入れ替えてよいかを決める（入力だけで決まる）。
    ''' (b) キーが手元のファイルのキーと同じ（大文字と小文字も区別する）。
    ''' (c) ファイルの期限の日が、今日より後で、手元のファイルの期限の日より後。
    ''' </summary>
    ''' <returns>入れ替えてよいときは Nothing、だめなときはわけの語（ログに出す。キーや日付の値は含めない）</returns>
    Public Shared Function CheckRefreshedLicense(today As Date, currentKey As String, currentExpiry As Date, newKey As String, newExpiry As Date) As String
        If String.IsNullOrEmpty(newKey) OrElse Not String.Equals(newKey, currentKey, StringComparison.Ordinal) Then Return "key_mismatch"
        If newExpiry.Date <= today.Date Then Return "not_after_today"
        If newExpiry.Date <= currentExpiry.Date Then Return "not_after_current_file"
        Return Nothing
    End Function

    ''' <summary>
    ''' 新しいライセンスファイルを自動で取得して入れ替えたときの知らせの文（日付は BuildLicenseNotice と同じ短い日付の形）。
    ''' UI スレッドで呼ぶ（表示の言語は UI スレッドの設定）。
    ''' </summary>
    Public Shared Function BuildRefreshedNotice(newExpiryDate As Date) As String
        Return Loc.SF("License_FileAutoRefreshed", FormatShortDate(newExpiryDate))
    End Function

    ''' <summary>
    ''' 手元のライセンスファイル（%APPDATA%\OpenDUMPViewer\license.status）のパス
    ''' </summary>
    Private Shared Function LicenseStatusPath() As String
        Dim appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenDUMPViewer")
        Return Path.Combine(appData, "license.status")
    End Function

    ''' <summary>
    ''' reason をログに出す語にする（知っている語のほかは unknown_reason）
    ''' </summary>
    Private Shared Function RefreshReasonWord(reason As String) As String
        If reason IsNot Nothing AndAlso Array.IndexOf(KnownRefreshReasons, reason) >= 0 Then Return reason
        Return "unknown_reason"
    End Function

    ''' <summary>
    ''' 新しいライセンスファイルの自動取得のログを 1 行出す（Trace。キー・ファイルの中身・端末の印は渡さない）
    ''' </summary>
    Private Shared Sub TraceRefresh(message As String)
        Trace.WriteLine(message, "License")
    End Sub
#End Region

#Region "ライセンス情報取得"
    ''' <summary>
    ''' 現在のライセンスファイルからHolder（使用者名/企業名）を取得。
    ''' 署名が正しく、今日がファイルの期限の日 + GraceDaysAfterFileExpiry 日までなら返す（オンライン確認はしない）。
    ''' </summary>
    Public Shared Function GetLicenseHolder() As String
        Try
            Dim appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenDUMPViewer")
            Dim statusPath = Path.Combine(appData, "license.status")
            If Not File.Exists(statusPath) Then Return ""
            Dim licenseKey As String = ""
            Dim holder As String = ""
            If TryReadLicenseWithinGrace(statusPath, licenseKey, holder) Then
                Return holder
            End If
            Return ""
        Catch
            Return ""
        End Try
    End Function
#End Region

End Class
