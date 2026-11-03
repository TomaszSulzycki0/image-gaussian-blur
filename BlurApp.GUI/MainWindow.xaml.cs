//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 1.0                                                                      //
//                                                                                  //
//////////////////////////////////////////////////////////////////////////////////////

using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace BlurApp.GUI
{

    public partial class MainWindow : Window
    {
        [DllImport("BlurCpp.Library.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Process")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ProcessNative(
            [In] byte[] src,
            [Out] byte[] result,
            int width,
            int height,
            int index_start,
            int index_end);

        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Method called when dragging a file over the drag & drop field
        /// Used to change the cursor style
        /// </summary>
        /// 
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        /// <summary>
        /// Method called when dropping a file over the drag & drop field
        /// Used for getting the image data and calling the processing method
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>

        private void Window_Drop(object sender, DragEventArgs e)
        {
            // If not a file
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

            // Get filenames
            var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            if (files.Length == 0) return;

            try
            {
                LoadAndProcess(files[0]);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not load image", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Method for displaying the original image and starting the algorithm
        /// 
        /// </summary>
        /// <param name="path"> Path to the image </param>
        private void LoadAndProcess(string path)
        {
            // Innitialize the bitmap
            var bitmap = new BitmapImage();
            bitmap.BeginInit();

            // Release the file instantly when loaded
            bitmap.CacheOption = BitmapCacheOption.OnLoad; 

            // Specify the path
            bitmap.UriSource = new Uri(path);

            bitmap.EndInit();

            // Make image unmodifiable
            bitmap.Freeze();

            // Set the XAML field to display the image
            OriginalImage.Source = bitmap;

            // Normalize any BMP to BGRA32
            var converted = NormalizeFormat(bitmap);

            // Number of pixels in row
            int w = converted.PixelWidth;

            // Number of pixels in column
            int h = converted.PixelHeight;

            // Convert to a 1D array of bytes
            byte[] pixels = BitmapToArray(converted, w, h);

            // Run the algorithm here
            byte[] result = Process(pixels, w, h);

            // Convert back and display next to the original
            ProcessedImage.Source = ArrayToBitmap(result, bitmap.DpiX, bitmap.DpiY, w, h);

            // Dispay image info
            StatusText.Text = $"{System.IO.Path.GetFileName(path)}  -  {w} x {h} px";
        }

        
        private static byte[] Process(byte[] src, int width, int height)
        {
            var result = new byte[4 * width * height];

            if (!ProcessNative(src, result, width, height, 0, 4 * width * height))
            {
                throw new InvalidOperationException("The C++ image processing DLL rejected the input.");
            }

            return result;
        }
        
        /// <summary>
        /// Method used to convert a BGRA32 bitmap to 1D array
        /// 
        /// </summary>
        /// <param name="source"> Input bitmap </param>
        /// <returns> 1D array </returns>
        private static byte[] BitmapToArray(FormatConvertedBitmap source, int width, int height)
        {
            // Bytes in row
            int stride = width * 4;

            // Image byte array
            var buffer = new byte[height * stride];

            // Copy data
            source.CopyPixels(buffer, stride, 0);

            return buffer;
        }

        /// <summary>
        /// Normalize any BMP format (8-bit, 24-bit, 32-bit...) to BGRA32
        /// 
        /// </summary>
        /// <param name="source"> Input BMP </param>
        /// <returns></returns>
        private static FormatConvertedBitmap NormalizeFormat(BitmapSource source)
        {
            return new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        }

        private static WriteableBitmap ArrayToBitmap(byte[] pixels, double dpiX, double dpiY, int width, int height)
        {
            // Bytes in row
            int stride = width * 4;

            // Create bitmap from array
            var wb = new WriteableBitmap(width, height, dpiX, dpiY, PixelFormats.Bgra32, null);
            wb.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
            wb.Freeze();

            return wb;
        }
    }
}