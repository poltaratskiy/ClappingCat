using System.ComponentModel;
using Microsoft.VisualStudio.Shell;

namespace ClappingCat
{
    public enum CatPosition
    {
        TopCenter,
        Center,
        BottomRight,
        BottomLeft
    }

    /// <summary>Tools → Options → Clapping Cat → General</summary>
    public class OptionsPage : DialogPage
    {
        [Category("General"), DisplayName("Enabled"), Description("Show the cat after a successful build.")]
        public bool Enabled { get; set; } = true;

        [Category("General"), DisplayName("Position"), Description("Where the cat appears inside the Visual Studio window.")]
        public CatPosition Position { get; set; } = CatPosition.BottomLeft;

        [Category("General"), DisplayName("Width (px)"), Description("Cat width in pixels. Height follows the video.")]
        public int Width { get; set; } = 260;

        [Category("Sound"), DisplayName("Play sound"), Description("Play the audio track of the video.")]
        public bool PlaySound { get; set; } = true;

        [Category("Sound"), DisplayName("Volume (0-100)")]
        public int Volume { get; set; } = 60;
    }
}