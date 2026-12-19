Imports System.IO
Imports System.Security.Cryptography
Imports System.Text

Public Class MenuStripLogics
    Public Shared Function ダンプファイルDToolStripMenuItem() As String
        Try
            'OpenFileDialogのインスタンスを作成
            Using OpenFileDialog As New OpenFileDialog
                OpenFileDialog.Title = Loc.S("Dialog_OpenDumpTitle")
                OpenFileDialog.Filter = Loc.S("Dialog_DumpFilter")
                OpenFileDialog.FilterIndex = 1
                OpenFileDialog.RestoreDirectory = True
                OpenFileDialog.CheckFileExists = True
                OpenFileDialog.CheckPathExists = True

                '初期フォルダをデスクトップに設定
                OpenFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)

                'ダイアログを表示
                If OpenFileDialog.ShowDialog() = DialogResult.OK Then
                    Dim dumpFilePath As String = OpenFileDialog.FileName

                    'ファイルパスを返す
                    Return dumpFilePath

                End If

            End Using
        Catch ex As Exception
            MessageBox.Show(Loc.SF("Dialog_FileSelectionError", ex.Message),
                            Loc.S("Title_Error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error)
        End Try

        'キャンセルまたはエラー時は空文字を返す
        Return String.Empty
    End Function

    Public Shared Sub ステータスバーSToolStripMenuItem()
        'ステータスバーの表示・非表示を切り替える
        If Open_DUMP_Viewer.ToolStripStatusLabel.Visible = True Then
            Open_DUMP_Viewer.ToolStripStatusLabel.Visible = False
            Open_DUMP_Viewer.ステータスバーSToolStripMenuItem.Checked = False
        Else
            Open_DUMP_Viewer.ToolStripStatusLabel.Visible = True
            Open_DUMP_Viewer.ステータスバーSToolStripMenuItem.Checked = True
        End If
    End Sub

    ' Use COMMON for shared license logic



    ''' <summary>
    ''' ライセンスファイルを選ばせ、署名の検証とオンライン確認で「使える」と判定したときだけ保存する。
    ''' 期限を過ぎて GraceDaysAfterFileExpiry 日の内のファイルは、オンライン確認が「使える」と答えたときだけ受ける。
    ''' サーバーが「無効」（HTTP 200 かつ valid:false）と答えたファイルは受けない。このとき「無効」回答の
    ''' 連続回数は進めず、登録済みのファイルも消さない。
    ''' 保存したときは、起動時と同じライセンスの知らせ（支払い・ファイルの期限）も出す。
    ''' </summary>
    ''' <returns>選んだファイルの判定。取り消し・エラーのときは Nothing</returns>
    Public Shared Function ライセンス認証ToolStripMenuItem() As LICENSE.LicenseDecision
        Try
            Using OpenFileDialog As New OpenFileDialog
                OpenFileDialog.Title = Loc.S("License_FileDialogTitle")
                OpenFileDialog.Filter = Loc.S("License_FileFilter")
                OpenFileDialog.FilterIndex = 1
                OpenFileDialog.RestoreDirectory = True
                OpenFileDialog.CheckFileExists = True
                OpenFileDialog.CheckPathExists = True
                OpenFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)

                If OpenFileDialog.ShowDialog() = DialogResult.OK Then
                    Dim licPath As String = OpenFileDialog.FileName
                    ' 「無効」回答の連続回数は数えない（数えるのは起動時の確認だけ）。
                    ' valid:false ならこのファイルを受けず、失効の文（期限の後か status が expired なら期限切れの文）を出すだけにする。
                    ' オンライン確認は最大 5 秒かかるので、その間は待ちカーソルを出す
                    Dim decision As LICENSE.LicenseDecision
                    Dim previousCursor = Cursor.Current
                    Cursor.Current = Cursors.WaitCursor
                    Try
                        decision = LICENSE.CheckLicenseFile(licPath, False)
                    Finally
                        Cursor.Current = previousCursor
                    End Try
                    If decision.Verdict <> LICENSE.LicenseVerdict.Usable Then
                        MessageBox.Show(decision.ErrorMessage, Loc.S("Title_AuthFailed"), MessageBoxButtons.OK, MessageBoxIcon.Error)
                        Return decision
                    End If
                    ' 認証成功時はAppDataにそのまま保存
                    Dim appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenDUMPViewer")
                    If Not Directory.Exists(appData) Then Directory.CreateDirectory(appData)
                    Dim statusPath = Path.Combine(appData, "license.status")
                    File.Copy(licPath, statusPath, True)
                    MessageBox.Show(Loc.S("License_Success"), Loc.S("Title_AuthSuccess"), MessageBoxButtons.OK, MessageBoxIcon.Information)
                    ' ステータスバーにHolder名を反映
                    COMMON.ReSet_StatusLavel()
                    ' 期限を過ぎて猶予の内のファイル・支払いを確認できないときは、起動時と同じ知らせを出す
                    ShowLicenseNotice(decision)
                    Return decision
                End If

            End Using
        Catch ex As Exception
            MessageBox.Show(Loc.SF("License_AuthError", ex.Message), Loc.S("Title_Error"), MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' ライセンスの知らせ（支払い・ファイルの期限）を出す（止めない。OK だけ。出すものが無ければ何もしない）。
    ''' 起動時に登録済みのファイルを確かめたときと、［ライセンス認証］でファイルを保存したときに使う。
    ''' </summary>
    Public Shared Sub ShowLicenseNotice(decision As LICENSE.LicenseDecision)
        Dim notice = LICENSE.BuildLicenseNotice(decision)
        If String.IsNullOrEmpty(notice) Then Return
        MessageBox.Show(notice, Loc.S("Title_Warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning)
    End Sub
End Class
