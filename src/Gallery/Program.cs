using ApexUI.Desktop;
using ApexUI.Gallery.Examples;

// "--phone" opens a phone-sized window, to see the small layout without a phone.
bool phone = args.Contains("--phone");

var platform = new DesktopPlatform("ApexUI Demo", phone ? 390 : 900, phone ? 844 : 700).WithIcon("res/ApexIcon.svg");
platform.SetMinimumSize(320, 480);
GalleryApp.Run(new UiHost(platform));
