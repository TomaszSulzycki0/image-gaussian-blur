//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 2.6                                                                      //
//                                                                                  //
//////////////////////////////////////////////////////////////////////////////////////

using System.Text;
using System.Globalization;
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
using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Win32;

namespace BlurApp.GUI
{

    public partial class MainWindow : Window
    {

        // Interface for processing methods
        private HorizontalPassGaussianBlurStrategy blurStrategy = new HorizontalPassCXX();

        // Time measured during last image processing
        private TimeSpan last_measured_time = TimeSpan.Zero;

        // The number of threads set from the GUI
        private int num_threads = 1;

        // Used for updating progress bar
        private int completed_passes;

        // Pixel byte array from input image
        private byte[]? originalPixels;

        // Width of input image
        private int originalWidth;

        // Height of input image
        private int originalHeight;

        // Dpix value of input image
        private double originalDpiX;

        // Dpiy value of input image
        private double originalDpiY;

        // Path of input image
        private string? originalImagePath;

        // List of the results from the analysis
        private List<AnalysisResult> analysisResults = new();

        // Analysis result record
        private sealed record AnalysisResult(
            string ImagePath,
            int Width,
            int Height,
            double Sigma,
            int Threads,
            int Measurement,
            double AsmMilliseconds,
            double CxxMilliseconds);

        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Method called when a processing method button is checked
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private void ProcessingMethod_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radioButton)
            {
                if (radioButton.Tag?.ToString() == "ASM")
                {
                    blurStrategy = new HorizontalPassASM();
                }
                else if (radioButton.Tag?.ToString() == "CXX")
                {
                    blurStrategy = new HorizontalPassCXX();

                }
            }
        }

        /// <summary>
        /// Method called when a thread selection button is checked
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private void ThreadButton_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radioButton && int.TryParse(radioButton.Tag?.ToString(), out int threads))
                num_threads = threads;
        }

        /// <summary>
        /// Method called when dragging a file over the drag & drop field
        /// Used to change the cursor style
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        /// <summary>
        /// Method called when dropping a file over the drag & drop field
        /// Used for getting the image data and calling the processing method
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>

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
            originalImagePath = path;
            analysisResults.Clear();
            ProcessedImage.Source = null;
            System.Threading.Interlocked.Exchange(ref completed_passes, 0);
            ProcessingProgressBar.Value = 0;

            // Dispay image info
            StatusText.Text = $"{System.IO.Path.GetFileName(path)}  -  {w} x {h} px";
        }

        /// <summary>
        /// Handles the click event for the process button.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private async void ProcessButton_Click(object sender, RoutedEventArgs e)
        {
            if (originalPixels is null) return;

            ProcessButton.IsEnabled = false;
            System.Threading.Interlocked.Exchange(ref completed_passes, 0);
            ProcessingProgressBar.Maximum = 2 * num_threads;
            ProcessingProgressBar.Value = 0;

            try
            {
                double sigma = SigmaSlider.Value;
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);

                byte[] result = await Task.Run(() => Process(originalPixels, originalWidth, originalHeight, sigma, blurStrategy, num_threads));
                ProcessedImage.Source = ArrayToBitmap(result, originalDpiX, originalDpiY, originalWidth, originalHeight);
                DataText.Text = $"σ: {sigma:F1}\nthread(s): {num_threads}\ntime: {last_measured_time.TotalMilliseconds} ms";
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
        /// Handles the click event for the run analysis button.
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private async void RunAnalysisButton_Click(object sender, RoutedEventArgs e)
        {
            if (originalPixels is null || originalImagePath is null)
            {
                return;
            }

            const int maxThreads = 64;
            const int measurementsPerConfiguration = 10;
            int[] threadConfigurations = [1, 2, 4, 8, 16, 32, maxThreads];
            double sigma = SigmaSlider.Value;
            byte[] pixels = originalPixels;
            string imagePath = originalImagePath;
            int width = originalWidth;
            int height = originalHeight;

            ProcessButton.IsEnabled = false;
            RunAnalysisButton.IsEnabled = false;
            SaveButton.IsEnabled = false;
            ProcessingProgressBar.Maximum = measurementsPerConfiguration * 2 * threadConfigurations.Sum();
            ProcessingProgressBar.Value = 0;
            Interlocked.Exchange(ref completed_passes, 0);

            try
            {
                List<AnalysisResult> results = await Task.Run(() =>
                {
                    var measuredResults = new List<AnalysisResult>(threadConfigurations.Length * measurementsPerConfiguration);
                    var asm = new HorizontalPassASM();
                    var cxx = new HorizontalPassCXX();

                    foreach (int threads in threadConfigurations)
                    {
                        for (int measurement = 1; measurement <= measurementsPerConfiguration; measurement++)
                        {
                            Process(pixels, width, height, sigma, asm, threads);
                            double asmMilliseconds = last_measured_time.TotalMilliseconds;

                            Process(pixels, width, height, sigma, cxx, threads);
                            double cxxMilliseconds = last_measured_time.TotalMilliseconds;

                            measuredResults.Add(new AnalysisResult(
                                imagePath,
                                width,
                                height,
                                sigma,
                                threads,
                                measurement,
                                asmMilliseconds,
                                cxxMilliseconds));
                        }
                    }

                    return measuredResults;
                });

                analysisResults = results;
                DataText.Text = $"Analysis completed\nσ: {sigma:F1}\nmeasurements: {results.Count}";
                SaveAnalysisResults();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not run analysis", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ProcessButton.IsEnabled = true;
                RunAnalysisButton.IsEnabled = true;
                SaveButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// Handles saving the processed image to a file.
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The event data.</param>
        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (ProcessedImage.Source is not BitmapSource image)
                return;

            SaveButton.IsEnabled = false;

            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Save processed image",
                    Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg;*.jpeg)|*.jpg;*.jpeg|Bitmap image (*.bmp)|*.bmp",
                    DefaultExt = ".png",
                    AddExtension = true,
                    FileName = "Processed image"
                };

                if (dialog.ShowDialog() != true)
                    return;

                BitmapEncoder encoder = System.IO.Path.GetExtension(dialog.FileName).ToLowerInvariant() switch
                {
                    ".jpg" or ".jpeg" => new JpegBitmapEncoder(),
                    ".bmp" => new BmpBitmapEncoder(),
                    _ => new PngBitmapEncoder()
                };

                encoder.Frames.Add(BitmapFrame.Create(image));

                using var stream = System.IO.File.Create(dialog.FileName);
                encoder.Save(stream);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not save image", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SaveButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// Handles the saving of the analysis spreadsheet
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        private void SaveAnalysisResults()
        {
            if (analysisResults.Count == 0)
                return;

            var dialog = new SaveFileDialog
            {
                Title = "Save analysis results",
                Filter = "Excel workbook (*.xlsx)|*.xlsx",
                DefaultExt = ".xlsx",
                AddExtension = true,
                FileName = "Gaussian blur analysis"
            };

            if (dialog.ShowDialog() != true)
                return;

            using (SpreadsheetDocument document = SpreadsheetDocument.Create(
                dialog.FileName,
                SpreadsheetDocumentType.Workbook))
            {
                WorkbookPart workbookPart = document.AddWorkbookPart();
                workbookPart.Workbook = new Workbook();

                WorksheetPart worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
                SheetData sheetData = new();
                worksheetPart.Worksheet = new Worksheet(sheetData);

                Sheets sheets = workbookPart.Workbook.AppendChild(new Sheets());
                sheets.Append(new Sheet
                {
                    Name = "Analysis",
                    SheetId = 1,
                    Id = workbookPart.GetIdOfPart(worksheetPart)
                });

                AnalysisResult metadata = analysisResults[0];
                sheetData.Append(CreateTextRow(
                    "Image",
                    "Width",
                    "Height",
                    "Sigma"));
                sheetData.Append(new Row(
                    CreateTextCell(metadata.ImagePath),
                    CreateNumberCell(metadata.Width),
                    CreateNumberCell(metadata.Height),
                    CreateNumberCell(metadata.Sigma, "F1")));
                sheetData.Append(new Row());
                sheetData.Append(CreateTextRow(
                    "Measurement",
                    "Threads",
                    "ASM time (ms)",
                    "CXX time (ms)"));

                foreach (AnalysisResult result in analysisResults)
                {
                    sheetData.Append(new Row(
                        CreateNumberCell(result.Measurement),
                        CreateNumberCell(result.Threads),
                        CreateNumberCell(result.AsmMilliseconds, "F4"),
                        CreateNumberCell(result.CxxMilliseconds, "F4")));
                }

                workbookPart.Workbook.Save();
            }
        }

        /// <summary>
        /// Helper method for creating a row for the spreadsheet
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        /// <param name="values">The values for the row.</param>
        private static Row CreateTextRow(params string[] values)
        {
            return new Row(values.Select(CreateTextCell));
        }

        /// <summary>
        /// Helper method for creating a text cell for the spreadsheet
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        /// <param name="value">The value for the cell.</param>
        private static Cell CreateTextCell(string value)
        {
            return new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(value))
            };
        }

        /// <summary>
        /// Helper method for creating a number cell for the spreadsheet
        /// 
        /// Method generated by GPT-5.6 Luna
        /// </summary>
        /// <param name="value">The value for the cell.</param>
        private static Cell CreateNumberCell<T>(T value, string? format = null)
        {
            string text = value switch
            {
                IFormattable formattable => formattable.ToString(format, CultureInfo.InvariantCulture),
                _ => value?.ToString() ?? string.Empty
            };

            return new Cell
            {
                DataType = CellValues.Number,
                CellValue = new CellValue(text)
            };
        }

        /// <summary>
        /// Genates a descrete 1D Gaussian kernel based on the provided sigma value.
        /// </summary>
        /// <param name="sigma"> Standard deviation. [0.5, 15] </param>
        /// <returns>Array of uint values representing the kernel weights.</returns>
        public static uint[] Generate1DKernel(double sigma)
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

            for (int i = 0; i < size; i++)
            {
                // Scale and round to the nearest integer
                uint scaledWeight = (uint)Math.Round(rawKernel[i] / minRawValue);

                // Ensure no weight is zero
                if (scaledWeight == 0) scaledWeight = 1;

                intKernel[i] = scaledWeight;
            }

            return intKernel;
        }

        /// <summary>
        /// Transposes a part of a 1D array representing a BGRA32 image.
        /// </summary>
        /// <param name="src">The source image data.</param>
        /// <param name="dest">The destination image data.</param>
        /// <param name="width">The width of the image. Positive value.</param>
        /// <param name="height">The height of the image. Positive value.</param>
        /// <param name="row_start">The starting row for transposition. Positive value.</param>
        /// <param name="row_end">The ending row for transposition. Value should be greater than row_start</param>
        /// <returns>The transposed image data.</returns>
        public static void TransposeImage(byte[] src, byte[] dest, int width, int height, int row_start, int row_end)
        {
            // Loop over each   xel and transpose the image
            for (int y = row_start; y < row_end; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int src_index = (y * width + x) * 4;
                    int dest_index = (x * height + y) * 4;
                    dest[dest_index] = src[src_index];         // B
                    dest[dest_index + 1] = src[src_index + 1]; // G
                    dest[dest_index + 2] = src[src_index + 2]; // R
                    dest[dest_index + 3] = src[src_index + 3]; // A
                }
            }
        }

        /// <summary>
        /// Performs a single pass of Gaussian blur followed by transposition on the image data using multiple threads.    
        /// </summary>
        /// <param name="src"> The source image data.</param>
        /// <param name="dest"> The destination image data.</param>
        /// <param name="threads"> The array of threads to use. Positive value.</param>
        /// <param name="kernel"> The Gaussian kernel as a 1D array of uints.</param>
        /// <param name="width"> The width of the image. Positive value.</param>
        /// <param name="height"> The height of the image. Positive value.</param>
        /// <param name="strategy"> The algorithm to use for bluring.</param>
        /// <param name="threadCount">  The number of threads. Should be greater than height.</param>
        /// <exception cref="ArgumentException"></exception>
        /// <exception cref="InvalidOperationException"></exception>
        /// <exception cref="AggregateException"></exception>
        private void SinglePassAndTranspose(
            byte[] src,
            byte[] dest,
            Thread[] threads,
            uint[] kernel,
            int width,
            int height,
            HorizontalPassGaussianBlurStrategy strategy,
            int threadCount)
        {
            // Validate the number of threads
            if (threadCount > height)
                throw new ArgumentException("Number of threads cannot exceed image height.");

            // Prepare an array to hold exceptions
            Exception?[] exceptions = new Exception?[threadCount];

            // The number of rows each thread will process
            int rows_per_thread = height / threadCount;

            // The result of blur pass
            var tmp_result = new byte[4 * width * height];

            // Perform the Gaussian blur and transpose using multiple threads
            for (int i = 0; i < threadCount; i++)
            {
                int thread_index = i;

                // Construct a new thread
                threads[i] = new Thread(() =>
                {
                    try
                    {
                        // Based on the threads index calculate which rows it should process
                        int row_start = thread_index * rows_per_thread;
                        int row_end = (thread_index == threadCount - 1) ? height : row_start + rows_per_thread;

                        // Call the Gaussian blur pass algorithm
                        if (!strategy.Run(src, tmp_result, kernel, kernel.Length, width, height, row_start, row_end))
                        {
                            throw new InvalidOperationException($"The image processing algorithm rejected the input.");
                        }

                        // Transform the assigned rows into columns 
                        TransposeImage(tmp_result, dest, width, height, row_start, row_end);

                        int completed = System.Threading.Interlocked.Increment(ref completed_passes);
                        Dispatcher.Invoke(() => ProcessingProgressBar.Value = completed);
                    }
                    catch (Exception ex)
                    {
                        // Safely capture exception thrown in different threads
                        exceptions[thread_index] = ex;
                    }
                });

                // Start the thread
                threads[i].Start();
            }

            // Wait for all threads to finish their work
            for (int i = 0; i < threadCount; i++)
            {
                threads[i].Join();
            }

            // If any thread threw - throw here
            foreach (var ex in exceptions)
            {
                if (ex != null)
                    throw new AggregateException("Image processing failed.", ex);
            }
        }

        /// <summary>
        /// Main processing method that applies Gaussian blur to the input image data using a separable convolution approach.
        /// </summary>
        /// <param name="src">The source image data.</param>
        /// <param name="width">The width of the image. Positive value.</param>
        /// <param name="height">The height of the image. Positive value.</param>
        /// <param name="sigma">The standard deviation for the Gaussian kernel. [0.5, 15]</param>
        /// <param name="strategy"> The algorithm to use for bluring.</param>
        /// <param name="threadCount">  The number of threads. Should be greater than height.</param>
        /// <returns>The blurred image data.</returns>
        /// <exception cref="InvalidOperationException"></exception>
        private byte[] Process(
            byte[] src,
            int width,
            int height,
            double sigma,
            HorizontalPassGaussianBlurStrategy strategy,
            int threadCount)
        {
            // Validate the input parameters
            if (src == null || src.Length != width * height * 4)
                throw new InvalidOperationException("Invalid source image data.");

            // Generate the Gaussian kernel based on the provided sigma value
            uint[] kernel = Generate1DKernel(sigma);

            // Prepare arrays for intermediate and final results
            var transposed_result_horizontal = new byte[4 * width * height];
            var final_result = new byte[4 * width * height];

            // Create an array of threads for parallel processing
            Thread[] threads = new Thread[threadCount];

            // Start the timer here to measure just the algorithm
            long start_time = Stopwatch.GetTimestamp();

            // Perform the first pass of Gaussian blur and transpose the result
            SinglePassAndTranspose(src, transposed_result_horizontal, threads, kernel, width, height, strategy, threadCount);

            // Perform the second pass of Gaussian blur and transpose the result back to the original orientation
            // We swap the width and height parameters because the image is transposed
            SinglePassAndTranspose(transposed_result_horizontal, final_result, threads, kernel, height, width, strategy, threadCount);

            // Stop the stopwatch just after finishing algorithm
            last_measured_time = Stopwatch.GetElapsedTime(start_time);

            return final_result;
        }

        /// <summary>
        /// Method used to convert a BGRA32 bitmap to 1D array.
        /// </summary>
        /// <param name="source"> Input bitmap </param>
        /// <param name="width"> The width of the input bitmap. Positive number.</param>
        /// <param name="height"> The height of the input bitmap. Positive number.</param>
        /// <returns> 1D array representing the input bitmap. </returns>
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
        /// Normalize any BMP format (8-bit, 24-bit, 32-bit...) to BGRA32.
        /// </summary>
        /// <param name="source"> Input BMP </param>
        /// <returns></returns>
        private static FormatConvertedBitmap NormalizeFormat(BitmapSource source)
        {
            return new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        }

        /// <summary>
        /// Converts an array of bytes (pixels) to a bitmap 
        /// </summary>
        /// <param name="pixels"> Array to convert.</param>
        /// <param name="dpiX"> Output dpix.</param>
        /// <param name="dpiY"> Output dpiy.</param>
        /// <param name="width"> Output bitmap width. Positive number.</param>
        /// <param name="height"> Output bitmap height. Positive number.</param>
        /// <returns></returns>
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