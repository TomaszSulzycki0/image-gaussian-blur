#include "pch.h"
#include "BlurCpp.Library.h"

BOOL __cdecl GaussianHorizontalPass(
	const unsigned char* src,
	unsigned char* result,
	const unsigned int* kernel,
	unsigned int kernel_weight_sum,
	int kernel_size,
	int width,
	int height,
	int index_start,
	int index_end)
{
	const int image_byte_count = width * height * 4;
	if (index_end > image_byte_count || index_start < 0 ||
		index_start >= index_end || kernel_size <= 0 ||
		kernel_size % 2 == 0)
	{
		return FALSE;
	}

	int row_start = index_start / (width * 4);
	int row_end = index_end / (width * 4);

	// Loop over all rows assigned to this thread
	for (int y = row_start; y < row_end; y++)
	{
		// Loop over all pixels in the row
		for (int x = 0; x < width; x++)
		{
			// Base pixel offset
			int i = (y * width + x) * 4;

			// Loop over color channels (R, G, B)
			for (int j = 0; j < 3; j++)
			{
				// Weighted average accumulator
				int sum = 0;

				// Compute the sum of the neighboring pixels weighted by the kernel
				for (int k = 0; k < kernel_size; k++)
				{
					// Calculate the x-coordinate of the neighboring pixel
					int neighbor_x = x + (k - ((kernel_size - 1) >> 1) );

					if (neighbor_x < 0 || neighbor_x >= width)
					{
						continue; // Skip out-of-bounds neighbors
					}
					
					// Calculate the index of the neighboring pixel in the source image
					int neighbor_index = ((y * width + neighbor_x) << 2) + j;

					sum += src[neighbor_index] * kernel[k];
				}

				// Divide by the sum of the kernel weights to compute the average
				result[i + j] = static_cast<unsigned char>(sum / kernel_weight_sum);
			}
			result[i + 3] = src[i + 3]; // Copy alpha channel
		}
	}

	return TRUE;
}