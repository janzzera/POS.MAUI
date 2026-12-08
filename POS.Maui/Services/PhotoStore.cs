using POS.Maui.Data;
#if ANDROID || IOS || MACCATALYST
using Microsoft.Maui.Graphics.Platform;
#endif

namespace POS.Maui.Services
{
    public static class PhotoStore
    {
        private static string Dir => Path.Combine(FileSystem.AppDataDirectory, "produce-photos");

        /// Returns the saved file path, or null if the user cancelled.
        public static async Task<string?> AcquireAsync(bool useCamera)
        {
            FileResult? file = useCamera
                ? (MediaPicker.Default.IsCaptureSupported ? await MediaPicker.Default.CapturePhotoAsync() : null)
                : await MediaPicker.Default.PickPhotoAsync();
            if (file is null) return null;

            Directory.CreateDirectory(Dir);
            var dest = Path.Combine(Dir, $"{Ids.New()}.jpg");

            await using var src = await file.OpenReadAsync();
            await using var dst = File.Create(dest);
#if ANDROID || IOS || MACCATALYST
        using var img = PlatformImage.FromStream(src);
        using var small = img.Downsize(512, disposeOriginal: false);   // 12 MP → ~512 px
        await small.SaveAsync(dst, ImageFormat.Jpeg, 0.8f);
#else
            await src.CopyToAsync(dst);
#endif
            return dest;
        }

        /// Deletes a photo only if it lives in our folder (never touches user gallery files).
        public static void DeleteIfOwned(string? path)
        {
            if (!string.IsNullOrEmpty(path) && path.StartsWith(Dir, StringComparison.Ordinal) && File.Exists(path))
                File.Delete(path);
        }
    }
}
