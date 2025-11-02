using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.PixelFormats;

// ===== CONFIGURATION =====
const string SourcePhotosPath = "/Volumes/Media/Published Collections/JPG Masters/75CentralPhotography Published"; // Path to folder containing source photos
const string OutputBasePath = "/Users/matt/Pictures/mosaic"; // Base path for output JPGs (will create _small.jpg, _medium.jpg, _large.jpg)
const double OutputAspectRatio = 16.0 / 9.0; // Width / Height (e.g., 16:9, 4:3, 1:1)
const int OutputLongEdgeSmall = 3840; // Pixels for the longer edge of SMALL output image
// ========================

try
{
    Console.WriteLine("MosaicR - Photo Mosaic Creator");
    Console.WriteLine("==============================\n");
    
    // Validate source directory
    if (!Directory.Exists(SourcePhotosPath))
    {
        Console.WriteLine($"Error: Source directory not found: {SourcePhotosPath}");
        return;
    }
    
    // Get all image files
    var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
    var imageFiles = Directory.GetFiles(SourcePhotosPath)
        .Where(f => imageExtensions.Contains(Path.GetExtension(f).ToLower()))
        .ToArray();
    
    if (imageFiles.Length == 0)
    {
        Console.WriteLine($"Error: No image files found in {SourcePhotosPath}");
        return;
    }
    
    Console.WriteLine($"Found {imageFiles.Length} images to process\n");
    
    // Shuffle images once for consistent placement across all sizes
    var shuffledImages = imageFiles.OrderBy(_ => Guid.NewGuid()).ToArray();
    
    // Calculate grid layout
    var (rows, cols) = CalculateOptimalGrid(imageFiles.Length, OutputAspectRatio);
    Console.WriteLine($"Grid layout: {rows} rows × {cols} columns = {rows * cols} tiles");
    Console.WriteLine($"Target aspect ratio: {OutputAspectRatio:F2}\n");
    
    // Define the three size variants
    var sizeVariants = new[]
    {
        (Scale: 1, Name: "small", LongEdge: OutputLongEdgeSmall),
        (Scale: 2, Name: "medium", LongEdge: OutputLongEdgeSmall * 2),
        (Scale: 4, Name: "large", LongEdge: OutputLongEdgeSmall * 4)
    };
    
    // Generate each size variant
    foreach (var variant in sizeVariants)
    {
        Console.WriteLine($"========== Creating {variant.Name.ToUpper()} mosaic ({variant.Scale}x) ==========");
        
        // Calculate output dimensions for this variant
        int outputWidth, outputHeight;
        if (OutputAspectRatio >= 1.0)
        {
            // Landscape or square - long edge is width
            outputWidth = variant.LongEdge;
            outputHeight = (int)(variant.LongEdge / OutputAspectRatio);
        }
        else
        {
            // Portrait - long edge is height
            outputHeight = variant.LongEdge;
            outputWidth = (int)(variant.LongEdge * OutputAspectRatio);
        }
        
        int tileWidth = outputWidth / cols;
        int tileHeight = outputHeight / rows;
        
        // Recalculate exact output dimensions to avoid any black borders
        int exactOutputWidth = tileWidth * cols;
        int exactOutputHeight = tileHeight * rows;
        double actualAspectRatio = (double)exactOutputWidth / exactOutputHeight;
        
        Console.WriteLine($"Tile size: {tileWidth}x{tileHeight} pixels");
        Console.WriteLine($"Output: {exactOutputWidth}x{exactOutputHeight} pixels (aspect ratio: {actualAspectRatio:F2})");
        
        // Create output image with exact dimensions
        using var outputImage = new Image<Rgba32>(exactOutputWidth, exactOutputHeight);
        
        int imageIndex = 0;
        Console.WriteLine("Processing images...");
        
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (imageIndex >= shuffledImages.Length)
                    break;
                
                var imagePath = shuffledImages[imageIndex];
                Console.Write($"\r  Image {imageIndex + 1}/{shuffledImages.Length}...");
                
                try
                {
                    using var sourceImage = Image.Load<Rgba32>(imagePath);
                    
                    // Resize to fit tile dimensions while maintaining aspect ratio
                    sourceImage.Mutate(x => x.Resize(new ResizeOptions
                    {
                        Size = new Size(tileWidth, tileHeight),
                        Mode = ResizeMode.Crop,
                        Position = AnchorPositionMode.Center
                    }));
                    
                    // Calculate position in output
                    int x = col * tileWidth;
                    int y = row * tileHeight;
                    
                    // Draw the tile onto the output image
                    outputImage.Mutate(ctx => ctx.DrawImage(sourceImage, new Point(x, y), 1f));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\n  Warning: Could not process {Path.GetFileName(imagePath)}: {ex.Message}");
                }
                
                imageIndex++;
            }
            
            if (imageIndex >= shuffledImages.Length)
                break;
        }
        
        // Create output path with size suffix
        var outputPath = $"{OutputBasePath}_{variant.Name}.jpg";
        Console.WriteLine($"\n  Saving to {outputPath}...");
        
        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }
        
        // Save as JPEG
        outputImage.SaveAsJpeg(outputPath);
        
        Console.WriteLine($"  ✓ {variant.Name.ToUpper()} mosaic complete! ({imageIndex} images used)\n");
    }
    
    Console.WriteLine("========================================");
    Console.WriteLine("All mosaics created successfully!");
    Console.WriteLine($"  • Small (1x):  {OutputBasePath}_small.jpg");
    Console.WriteLine($"  • Medium (2x): {OutputBasePath}_medium.jpg");
    Console.WriteLine($"  • Large (4x):  {OutputBasePath}_large.jpg");
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    Console.WriteLine(ex.StackTrace);
}

static (int rows, int cols) CalculateOptimalGrid(int imageCount, double targetAspectRatio)
{
    // Find the grid dimensions that best match the target aspect ratio
    // while using ALL images with no empty spaces
    int bestRows = 1;
    int bestCols = imageCount;
    double bestRatioDiff = double.MaxValue;
    
    for (int rows = 1; rows <= imageCount; rows++)
    {
        // Check if imageCount divides evenly by rows (no leftover spaces)
        if (imageCount % rows != 0)
            continue;
            
        int cols = imageCount / rows;
        double gridAspectRatio = (double)cols / rows;
        double ratioDiff = Math.Abs(gridAspectRatio - targetAspectRatio);
        
        if (ratioDiff < bestRatioDiff)
        {
            bestRatioDiff = ratioDiff;
            bestRows = rows;
            bestCols = cols;
        }
    }
    
    return (bestRows, bestCols);
}
