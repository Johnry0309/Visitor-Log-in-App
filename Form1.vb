Imports AForge
Imports AForge.Video
Imports AForge.Video.DirectShow
Imports System.Data.SQLite
Imports System.IO

Public Class Form1
    ' CAMERA + DATABASE VARIABLES
    Dim cameras As FilterInfoCollection
    Dim camera As VideoCaptureDevice
    Dim dbPath As String = Application.StartupPath & "\VisitorDB.db"
    Dim con As New SQLiteConnection($"Data Source={Application.StartupPath}\VisitorDB.db;Version=3;")

    ' PHOTO + COUNTDOWN VARIABLES
    Dim countdown As Integer = 5
    Dim savePath As String = Application.StartupPath & "\VisitorPhotos\"
    Dim capturing As Boolean = False
    Dim cameraInitialized As Boolean = False

    ' FORM LOAD
    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' CREATE DATABASE FILE IF MISSING
        If Not File.Exists(dbPath) Then
            SQLiteConnection.CreateFile(dbPath)
            con.Open()
            Dim createTable As String =
                "CREATE TABLE Visitors (
                    ID INTEGER PRIMARY KEY AUTOINCREMENT,
                    VisitorName TEXT,
                    TimeIn TEXT,
                    PhotoPath TEXT)"
            Dim cmd As New SQLiteCommand(createTable, con)
            cmd.ExecuteNonQuery()
            con.Close()
        End If

        ' CONFIGURE DATAGRIDVIEW
        With DataGridView1
            .ReadOnly = True
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            .AllowUserToAddRows = False
            .AllowUserToDeleteRows = False
            .AllowUserToResizeRows = False
            .AllowUserToResizeColumns = True
            .ScrollBars = ScrollBars.Both
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect
            .MultiSelect = False
        End With

        ' HIDE COUNTDOWN LABEL INITIALLY
        Label2.Visible = False
        Label2.TextAlign = ContentAlignment.MiddleCenter

        ' LOAD EXISTING RECORDS
        LoadVisitors()
    End Sub

    ' CAMERA START ON DEMAND
    Private Sub StartCamera()
        Try
            cameras = New FilterInfoCollection(FilterCategory.VideoInputDevice)
            If cameras.Count > 0 Then
                camera = New VideoCaptureDevice(cameras(0).MonikerString)
                AddHandler camera.NewFrame, AddressOf CaptureFrame
                camera.VideoResolution = camera.VideoCapabilities(0)
                camera.Start()
                cameraInitialized = True
                Label4.Visible = False
            Else
                MessageBox.Show("No camera detected.")
            End If
        Catch ex As Exception
            MessageBox.Show("Camera error: " & ex.Message)
        End Try
    End Sub

    ' CAMERA FEED
    Private Sub CaptureFrame(sender As Object, eventArgs As NewFrameEventArgs)
        Try
            Dim frame As Bitmap = CType(eventArgs.Frame.Clone(), Bitmap)
            PictureBox1.SizeMode = PictureBoxSizeMode.StretchImage
            PictureBox1.Image = frame
        Catch
        End Try
    End Sub

    ' START COUNTDOWN
    Private Sub Button1_Click(sender As Object, e As EventArgs) Handles Button1.Click
        If TextBox1.Text.Trim() = "" Then
            MessageBox.Show("Please enter visitor name first.")
            Return
        End If

        ' START CAMERA ONLY WHEN CAPTURING
        If Not cameraInitialized Then
            StartCamera()
            Threading.Thread.Sleep(1000) ' small delay to stabilize
        End If

        ' CREATE FOLDER IF MISSING
        If Not Directory.Exists(savePath) Then
            Directory.CreateDirectory(savePath)
        End If

        countdown = 5
        Label2.Text = countdown.ToString()
        Label2.Visible = True
        capturing = True
        Timer1.Interval = 1000
        Timer1.Start()
    End Sub

    ' TIMER — COUNTDOWN LOGIC
    Private Sub Timer1_Tick(sender As Object, e As EventArgs) Handles Timer1.Tick
        If capturing Then
            countdown -= 1
            If countdown > 0 Then
                Label2.Text = countdown.ToString()
            Else
                Timer1.Stop()
                Label2.Visible = False
                capturing = False
                CaptureAndSavePhoto()
            End If
        End If
    End Sub

    ' CAPTURE + SAVE PHOTO + RECORD IN DATABASE
    Private Sub CaptureAndSavePhoto()
        Try
            If PictureBox1.Image Is Nothing Then
                MessageBox.Show("No camera frame available.")
                Return
            End If

            ' SAFELY CLONE FRAME
            Dim imgCopy As Bitmap = CType(PictureBox1.Image.Clone(), Bitmap)

            ' SAVE PHOTO
            Dim filename As String = savePath &
                TextBox1.Text.Trim().Replace(" ", "_") & "_" &
                DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".jpg"
            imgCopy.Save(filename, Imaging.ImageFormat.Jpeg)
            imgCopy.Dispose()

            Dim timestamp As String = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

            ' SAVE TO DATABASE
            con.Open()
            Dim cmd As New SQLiteCommand("INSERT INTO Visitors (VisitorName, TimeIn, PhotoPath) VALUES (@n, @t, @p)", con)
            cmd.Parameters.AddWithValue("@n", TextBox1.Text.Trim())
            cmd.Parameters.AddWithValue("@t", timestamp)
            cmd.Parameters.AddWithValue("@p", filename)
            cmd.ExecuteNonQuery()
            con.Close()

            ' REFRESH GRID (SHOW LAST 50 ONLY)
            LoadVisitors()
            MessageBox.Show("Visitor logged successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information)

            ' TURN OFF CAMERA AFTER CAPTURE TO PREVENT HEAT
            StopCamera()

            ' CLEAR THE PICTUREBOX IMAGE TO AVOID FROZEN FRAME
            If PictureBox1.Image IsNot Nothing Then
                PictureBox1.Image.Dispose()
                PictureBox1.Image = Nothing
            End If

        Catch ex As Exception
            MessageBox.Show("Error saving photo: " & ex.Message)
            If con.State = ConnectionState.Open Then con.Close()
        End Try
    End Sub

    ' LOAD VISITOR RECORDS INTO DATAGRIDVIEW
    Private Sub LoadVisitors()
        Try
            Dim dt As New DataTable
            Dim da As New SQLiteDataAdapter("SELECT * FROM Visitors ORDER BY ID DESC LIMIT 50", con)
            da.Fill(dt)
            DataGridView1.DataSource = dt
        Catch ex As Exception
            MessageBox.Show("Error loading records: " & ex.Message)
        End Try
    End Sub

    ' CAMERA STOP FUNCTION
    Private Sub StopCamera()
        Try
            If camera IsNot Nothing AndAlso camera.IsRunning Then
                RemoveHandler camera.NewFrame, AddressOf CaptureFrame
                camera.SignalToStop()
                camera.WaitForStop()
                camera = Nothing
                cameraInitialized = False
                Label4.Visible = True
            End If
        Catch
        End Try
    End Sub

    ' CLEANUP CAMERA WHEN EXITING
    Private Sub Form1_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
        StopCamera()
    End Sub
End Class
