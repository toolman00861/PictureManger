using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ImageMagick;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;

namespace PictureManager;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private string? currentImagePath;
    private BitmapImage? originalBitmap;
    private BitmapImage? processedBitmap;
    private string? processedImagePath;
    private bool isProcessing = false;

    public MainWindow()
    {
        InitializeComponent();
        FormatComboBox.SelectedIndex = 0; // 默认选择JPG格式
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var openFileDialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp|所有文件|*.*",
            Title = "选择图片"
        };

        if (openFileDialog.ShowDialog() == true)
        {
            LoadImage(openFileDialog.FileName);
        }
    }

    private void LoadImage(string filePath)
    {
        try
        {
            currentImagePath = filePath;
            FilePath.Text = filePath;

            // 加载原始图片
            originalBitmap = new BitmapImage();
            originalBitmap.BeginInit();
            originalBitmap.CacheOption = BitmapCacheOption.OnLoad;
            originalBitmap.UriSource = new Uri(filePath);
            originalBitmap.EndInit();

            SourceImage.Source = originalBitmap;

            // 显示原始图片信息
            var fileInfo = new FileInfo(filePath);
            SourceImageInfo.Text = $"{originalBitmap.PixelWidth} x {originalBitmap.PixelHeight} | {(fileInfo.Length / 1024.0):F2} KB";

            // 清除处理后的图片
            ProcessedImage.Source = null;
            ProcessedImageInfo.Text = string.Empty;
            processedImagePath = null;

            // 启用按钮
            EnableButtons(true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"加载图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CompressButton_Click(object sender, RoutedEventArgs e)
    {
        if (currentImagePath == null || isProcessing)
            return;

        CompressImage();
    }

    private void ConvertButton_Click(object sender, RoutedEventArgs e)
    {
        if (currentImagePath == null || isProcessing)
            return;

        ConvertImage();
    }

    private async void CompressImage()
    {
        try
        {
            isProcessing = true;
            EnableButtons(false);
            StatusTextBlock.Text = "正在压缩...";

            await Task.Run(() =>
            {
                // 创建临时文件路径
                string tempFilePath = Path.Combine(Path.GetTempPath(), $"compressed_{Path.GetFileName(currentImagePath)}");

                // 使用ImageMagick进行压缩
                using (var image = new MagickImage(currentImagePath!))
                {
                    // 设置压缩质量
                    int quality = 0;
                    Dispatcher.Invoke(() =>
                    {
                        quality = (int)QualitySlider.Value;
                    });
                    image.Quality = (uint)quality;

                    // 调整大小（如果需要）
                    bool resize = false;
                    int width = 0, height = 0;

                    Dispatcher.Invoke(() =>
                    {
                        resize = ResizeCheckBox.IsChecked == true;
                        if (resize)
                        {
                            if (int.TryParse(WidthTextBox.Text, out int w) && w > 0)
                                width = w;
                            if (int.TryParse(HeightTextBox.Text, out int h) && h > 0)
                                height = h;
                        }
                    });

                    if (resize && (width > 0 || height > 0))
                    {
                        // 如果只指定了一个维度，保持纵横比
                        if (width == 0)
                            width = (int)(image.Width * (height / (double)image.Height));
                        else if (height == 0)
                            height = (int)(image.Height * (width / (double)image.Width));

                        image.Resize((uint)width, (uint)height);
                    }

                    // 保存压缩后的图片
                    image.Write(tempFilePath);
                }

                processedImagePath = tempFilePath;
            });

            // 显示处理后的图片
            DisplayProcessedImage();
            StatusTextBlock.Text = "压缩完成";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"压缩图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusTextBlock.Text = "压缩失败";
        }
        finally
        {
            isProcessing = false;
            EnableButtons(true);
        }
    }

    private async void ConvertImage()
    {
        try
        {
            isProcessing = true;
            EnableButtons(false);
            StatusTextBlock.Text = "正在转换格式...";

            string selectedFormat = string.Empty;
            bool keepOriginalFormat = false;

            Dispatcher.Invoke(() =>
            {
                var selectedItem = FormatComboBox.SelectedItem as ComboBoxItem;
                selectedFormat = selectedItem?.Content.ToString() ?? "JPG";
                keepOriginalFormat = KeepOriginalFormatCheckBox.IsChecked == true;
            });

            // 如果选择保留原始格式，则不进行转换
            if (keepOriginalFormat)
            {
                System.Windows.MessageBox.Show("已选择保留原始格式，不进行格式转换。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                isProcessing = false;
                EnableButtons(true);
                return;
            }

            await Task.Run(() =>
            {
                // 创建临时文件路径
                string extension = selectedFormat.ToLower();
                if (extension == "jpg") extension = "jpeg";
                string tempFilePath = Path.Combine(Path.GetTempPath(), $"converted_{Path.GetFileNameWithoutExtension(currentImagePath)}.{extension}");

                // 使用ImageMagick进行格式转换
                using (var image = new MagickImage(currentImagePath!))
                {
                    // 设置格式
                    image.Format = GetMagickFormat(selectedFormat);

                    // 保存转换后的图片
                    image.Write(tempFilePath);
                }

                processedImagePath = tempFilePath;
            });

            // 显示处理后的图片
            DisplayProcessedImage();
            StatusTextBlock.Text = $"格式转换为 {selectedFormat} 完成";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"转换格式失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusTextBlock.Text = "转换失败";
        }
        finally
        {
            isProcessing = false;
            EnableButtons(true);
        }
    }

    private MagickFormat GetMagickFormat(string format)
    {
        return format.ToUpper() switch
        {
            "JPG" => MagickFormat.Jpeg,
            "PNG" => MagickFormat.Png,
            "BMP" => MagickFormat.Bmp,
            "GIF" => MagickFormat.Gif,
            "TIFF" => MagickFormat.Tiff,
            "WEBP" => MagickFormat.WebP,
            _ => MagickFormat.Jpeg
        };
    }

    private void DisplayProcessedImage()
    {
        if (processedImagePath == null)
            return;

        try
        {
            // 加载处理后的图片
            processedBitmap = new BitmapImage();
            processedBitmap.BeginInit();
            processedBitmap.CacheOption = BitmapCacheOption.OnLoad;
            processedBitmap.UriSource = new Uri(processedImagePath);
            processedBitmap.EndInit();

            ProcessedImage.Source = processedBitmap;

            // 显示处理后图片信息
            var fileInfo = new FileInfo(processedImagePath);
            ProcessedImageInfo.Text = $"{processedBitmap.PixelWidth} x {processedBitmap.PixelHeight} | {(fileInfo.Length / 1024.0):F2} KB";

            // 计算压缩率
            if (originalBitmap != null)
            {
                var originalFileInfo = new FileInfo(currentImagePath!);
                double compressionRatio = 100 - (fileInfo.Length / (double)originalFileInfo.Length * 100);
                ProcessedImageInfo.Text += $" | 压缩率: {compressionRatio:F2}%";
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"显示处理后图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (processedImagePath == null)
        {
            System.Windows.MessageBox.Show("没有可保存的处理后图片", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var saveFileDialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = Path.GetFileName(processedImagePath),
            DefaultExt = Path.GetExtension(processedImagePath),
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp|所有文件|*.*"
        };

        if (saveFileDialog.ShowDialog() == true)
        {
            try
            {
                File.Copy(processedImagePath, saveFileDialog.FileName, true);
                StatusTextBlock.Text = "保存成功";
                System.Windows.MessageBox.Show("图片已成功保存", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"保存图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ResizeCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
    {
        ResizeOptionsGrid.Visibility = ResizeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        // 如果勾选了调整大小，并且原始图片已加载，则填充默认的宽高值
        if (ResizeCheckBox.IsChecked == true && originalBitmap != null)
        {
            WidthTextBox.Text = originalBitmap.PixelWidth.ToString();
            HeightTextBox.Text = originalBitmap.PixelHeight.ToString();
        }
    }

    private void EnableButtons(bool enable)
    {
        // 启用或禁用按钮
        var buttons = new[] { "CompressButton", "ConvertButton", "SaveButton", "BrowseButton", "BatchProcessButton" };
        foreach (var buttonName in buttons)
        {
            if (FindName(buttonName) is System.Windows.Controls.Button button)
            {
                button.IsEnabled = enable;
            }
        }
    }

    private async void BatchProcessButton_Click(object sender, RoutedEventArgs e)
    {
        // 选择文件夹
        var folderDialog = new FolderBrowserDialog();
        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            // 选择输出文件夹
            var outputFolderDialog = new FolderBrowserDialog
            {
                Description = "选择输出文件夹"
            };
            if (outputFolderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                try
                {
                    isProcessing = true;
                    EnableButtons(false);
                    StatusTextBlock.Text = "正在批量处理...";

                    // 获取所有图片文件
                    var imageFiles = Directory.GetFiles(folderDialog.SelectedPath)
                        .Where(file => IsImageFile(file))
                        .ToList();

                    if (imageFiles.Count == 0)
                    {
                        System.Windows.MessageBox.Show("所选文件夹中没有找到图片文件", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        isProcessing = false;
                        EnableButtons(true);
                        return;
                    }

                    // 获取处理选项
                    int quality = (int)QualitySlider.Value;
                    bool resize = ResizeCheckBox.IsChecked == true;
                    int width = 0, height = 0;
                    
                    if (resize)
                    {
                        if (int.TryParse(WidthTextBox.Text, out int w) && w > 0)
                            width = w;
                        if (int.TryParse(HeightTextBox.Text, out int h) && h > 0)
                            height = h;
                    }

                    var selectedItem = FormatComboBox.SelectedItem as ComboBoxItem;
                    string selectedFormat = selectedItem?.Content.ToString() ?? "JPG";
                    bool keepOriginalFormat = KeepOriginalFormatCheckBox.IsChecked == true;

                    int processedCount = 0;
                    int totalCount = imageFiles.Count;

                    await Task.Run(() =>
                    {
                        foreach (var file in imageFiles)
                        {
                            try
                            {
                                // 确定输出格式
                                string outputExtension;
                                MagickFormat outputFormat;
                                
                                if (keepOriginalFormat)
                                {
                                    outputExtension = Path.GetExtension(file);
                                    outputFormat = MagickFormat.Unknown; // 使用原始格式
                                }
                                else
                                {
                                    outputExtension = "." + selectedFormat.ToLower();
                                    if (outputExtension == ".jpg") outputExtension = ".jpeg";
                                    outputFormat = GetMagickFormat(selectedFormat);
                                }

                                // 创建输出文件路径
                                string outputFileName = Path.GetFileNameWithoutExtension(file) + "_processed" + outputExtension;
                                string outputPath = Path.Combine(outputFolderDialog.SelectedPath, outputFileName);

                                // 处理图片
                                using (var image = new MagickImage(file))
                                {
                                    // 设置质量
                                    image.Quality = (uint)quality;

                                    // 调整大小
                                    if (resize && (width > 0 || height > 0))
                                    {
                                        int resizeWidth = width;
                                        int resizeHeight = height;

                                        // 如果只指定了一个维度，保持纵横比
                                        if (resizeWidth == 0)
                                            resizeWidth = (int)(image.Width * (resizeHeight / (double)image.Height));
                                        else if (resizeHeight == 0)
                                            resizeHeight = (int)(image.Height * (resizeWidth / (double)image.Width));

                                        image.Resize((uint)resizeWidth, (uint)resizeHeight);
                                    }

                                    // 设置输出格式
                                    if (outputFormat != MagickFormat.Unknown)
                                        image.Format = outputFormat;

                                    // 保存处理后的图片
                                    image.Write(outputPath);
                                }

                                processedCount++;
                                Dispatcher.Invoke(() =>
                                {
                                    StatusTextBlock.Text = $"正在批量处理... ({processedCount}/{totalCount})";
                                });
                            }
                            catch (Exception ex)
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    System.Windows.MessageBox.Show($"处理文件 {Path.GetFileName(file)} 失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                });
                            }
                        }
                    });

                    StatusTextBlock.Text = $"批量处理完成，成功处理 {processedCount}/{totalCount} 个文件";
                    System.Windows.MessageBox.Show($"批量处理完成，成功处理 {processedCount}/{totalCount} 个文件", "完成", MessageBoxButton.OK, MessageBoxImage.Information);

                    // 打开输出文件夹
                    Process.Start("explorer.exe", outputFolderDialog.SelectedPath);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"批量处理失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    StatusTextBlock.Text = "批量处理失败";
                }
                finally
                {
                    isProcessing = false;
                    EnableButtons(true);
                }
            }
        }
    }

    private bool IsImageFile(string filePath)
    {
        string extension = Path.GetExtension(filePath).ToLower();
        return new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".tif", ".webp" }.Contains(extension);
    }
}