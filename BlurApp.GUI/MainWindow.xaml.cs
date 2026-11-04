//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 1.4                                                                      //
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
using System.Windows.Threading;

namespace BlurApp.GUI
{

    public partial class MainWindow : Window
    {
        private static uint num_threads = 1;
        private byte[]? originalPixels;
        private int originalWidth;
        private int originalHeight;
        private double originalDpiX;
        private double originalDpiY;
        

        [DllImport("BlurCpp.Library.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GaussianHorizontalPass")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GaussianHorizontalPass(
            [In] byte[] src,
            [Out] byte[] result,
            [In] uint[] kernel,
            uint kernel_weight_sum,
            int kernel_size,
            int width,
            int height,
            int row_start,
            int row_end);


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
                LoadImage(files[0]);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not load image", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Method for displaying the original image
        /// 
        /// </summary>
        /// <param name="path"> Path to the image </param>
        private void LoadImage(string path)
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

            originalPixels = pixels;
            originalWidth = w;
            originalHeight = h;
            originalDpiX = bitmap.DpiX;
            originalDpiY = bitmap.DpiY;
            ProcessedImage.Source = null;

            // Dispay image info
            StatusText.Text = $"{System.IO.Path.GetFileName(path)}  -  {w} x {h} px";
        }

        private async void ProcessButton_Click(object sender, RoutedEventArgs e)
        {
            if (originalPixels is null) return;

            ProcessButton.IsEnabled = false;

            try
            {
                double sigma = SigmaSlider.Value;
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);

                byte[] result = await Task.Run(() => Process(originalPixels, originalWidth, originalHeight, sigma));
                ProcessedImage.Source = ArrayToBitmap(result, originalDpiX, originalDpiY, originalWidth, originalHeight);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not process image", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ProcessButton.IsEnabled = true;
            }
        }



        /// <summary>
        /// Genates a descrete 1D Gaussian kernel based on the provided sigma value.
        /// 
        /// </summary>
        /// <param name="sigma"> Standard deviation.</param>
        /// <param name="kernelSum"> Sum of all weights in the kernel.</param>
        /// <returns>Array of uint values representing the kernel weights.</returns>
        public static uint[] Generate1DKernel(double sigma, out uint kernelSum)
        {
            if (sigma <= 0)
                throw new ArgumentException("Sigma must be greater than zero.", nameof(sigma));

            // Calculate the radius and size of the kernel
            int radius = (int)Math.Ceiling(3.0 * sigma);
            int size = (2 * radius) + 1;

            double[] rawKernel = new double[size];

            // Helper variable for the Gaussian function
            double twoSigmaSq = 2.0 * sigma * sigma;
            double minRawValue = double.MaxValue;

            // Generate the raw weights from the Gaussian function
            for (int i = 0; i < size; i++)
            {
                int x = i - radius;
                // Skip the constant multiplier 1/(sqrt(2*PI)*sigma), as we will scale everything anyway
                double weight = Math.Exp(-(x * x) / twoSigmaSq);
                rawKernel[i] = weight;

                // Find the minimum non-zero weight for scaling
                if (weight < minRawValue && weight > 0)
                {
                    minRawValue = weight;
                }
            }

            // Scale the weights to integers and ensure no weight is zero
            uint[] intKernel = new uint[size];
            kernelSum = 0;

            for (int i = 0; i < size; i++)
            {
                // Scale and round to the nearest integer
                uint scaledWeight = (uint)Math.Round(rawKernel[i] / minRawValue);

                // Ensure no weight is zero
                if (scaledWeight == 0) scaledWeight = 1;

                intKernel[i] = scaledWeight;
                kernelSum += scaledWeight;
            }

            return intKernel;
        }
        
        public static byte[] TransposeImage(byte[] src, int width, int height)
        {
            // Result of the transposition
            var transposed = new byte[src.Length];

            // Loop over each pixel and transpose the image
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int src_index = (y * width + x) * 4;
                    int dest_index = (x * height + y) * 4;
                    transposed[dest_index] = src[src_index];         // B
                    transposed[dest_index + 1] = src[src_index + 1]; // G
                    transposed[dest_index + 2] = src[src_index + 2]; // R
                    transposed[dest_index + 3] = src[src_index + 3]; // A
                }
            }
            return transposed;
        }
        private static byte[] Process(byte[] src, int width, int height, double sigma)
        {
            uint kernel_weight_sum;
            uint[] kernel = Generate1DKernel(sigma, out kernel_weight_sum);

            var result_horizontal = new byte[4 * width * height];

            int row_start = 0;
            int row_end = height;

            if (!GaussianHorizontalPass(src, result_horizontal, 
                    kernel, kernel_weight_sum, kernel.Length, 
                    width, height, 
                    row_start, row_end))
            {
                throw new InvalidOperationException($"The C++ image processing DLL rejected the input.");
            }

            var transposed_result_horizontal = TransposeImage(result_horizontal, width, height);
            var result_vertical = new byte[4 * width * height];

            row_end = width;
            if (!GaussianHorizontalPass(transposed_result_horizontal, result_vertical,
                    kernel, kernel_weight_sum, kernel.Length,
                    height, width, 
                    row_start, row_end))
            {
                throw new InvalidOperationException($"The C++ image processing DLL rejected the input.");
            }

            return TransposeImage(result_vertical, height, width);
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