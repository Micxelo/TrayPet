using TrayPet.Themes;

namespace TrayPet.WinForms;

public class MainForm : NeoForm
{
    public MainForm()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(13, 28);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(800, 450);
        Name = nameof(MainForm);
        Text = "TrayPet";
        ExtendContentToTitleBar = true;
        ResumeLayout(false);
    }
}
