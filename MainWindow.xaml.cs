private static System.Windows.Media.Imaging.BitmapSource? ExtractIcon(string exePath)
{
    try
    {
        using (System.Drawing.Icon? gameIcon =
               System.Drawing.Icon.ExtractAssociatedIcon(exePath))
        {
            if (gameIcon == null)
                return null;

            var bitmap = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                gameIcon.Handle,
                System.Windows.Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(96, 96));

            bitmap.Freeze();

            return bitmap;
        }
    }
    catch
    {
        return null;
    }
}
