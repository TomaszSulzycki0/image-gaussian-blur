//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 1.7                                                                      //
//                                                                                  //
//////////////////////////////////////////////////////////////////////////////////////

#include "pch.h"
#include "BlurCpp.Library.h"

BOOL __cdecl GaussianHorizontalPassCXX(
	const unsigned char* src,
	unsigned char* result,
	const unsigned int* kernel,
	int kernel_size,
	int width,
	int height,
	int row_start,
	int row_end)
{
	if (row_end > height || row_start < 0 ||
		row_start >= row_end || kernel_size <= 0 ||
		kernel_size % 2 == 0)
	{
		return FALSE;
	}
	
	int baseline_kernel_weight_sum = 0;

	// Calculate the baseline kernel weight sum
	for (int i = 0; i < kernel_size; i++)
	{
		baseline_kernel_weight_sum += kernel[i];
	}

	int kernel_center = (kernel_size - 1) >> 1;

	// Loop over all rows assigned to this thread
	for (int y = row_start; y < row_end; y++)
	{
		// Precompute the row offset for efficiency
		int row_offset = (y * width) << 2;

		// Loop over left edge 
		for (int x = 0; x < kernel_center; x++)
		{
			// Base pixel offset
			int i = row_offset + (x << 2);

			// Loop over color channels
			for (int j = 0; j < 3; j++)
			{
				// Calculate the offset for the current channel
				int channel_row_offset = row_offset + j;

				// Sum of the neighboring pixels weighted by the kernel
				int sum = 0;

				// Sum of the kernel weights for normalization
				int kernel_weight_sum = 0;

				// Compute the sum
				for (int k = 0; k < kernel_size; k++)
				{
					// Calculate the x-coordinate of the neighboring pixel
					int neighbor_x = x + (k - kernel_center);

					if (neighbor_x < 0)
					{
						continue; // Skip out-of-bounds neighbors
					}
					
					// Calculate the index of the neighboring pixel in the source image
					// int neighbor_index = ((y * width + neighbor_x) << 2) + j;
					int neighbor_index = channel_row_offset + (neighbor_x << 2);

					// Accumulate the weighted sum and the kernel weight sum
					sum += src[neighbor_index] * kernel[k];
					kernel_weight_sum += kernel[k];
				}

				// Divide by the sum of the kernel weights to compute the average
				result[i + j] = static_cast<unsigned char>(sum / kernel_weight_sum);
			}
			result[i + 3] = src[i + 3]; // Copy alpha channel
		}

		// Loop over main image area
		for (int x = kernel_center; x < width - kernel_center; x++)
		{
			// Base pixel offset
			int i = row_offset + (x << 2);

			// Loop over color channels
			for (int j = 0; j < 3; j++)
			{
				// Calculate the offset for the current channel
				int channel_row_offset = row_offset + j;

				// Sum of the neighboring pixels weighted by the kernel
				int sum = 0;

				// Compute the sum
				for (int k = 0; k < kernel_size; k++)
				{
					// Calculate the x-coordinate of the neighboring pixel
					int neighbor_x = x + (k - kernel_center);

					// Calculate the index of the neighboring pixel in the source image
					int neighbor_index = channel_row_offset + (neighbor_x << 2);

					// Accumulate the weighted sum
					sum += src[neighbor_index] * kernel[k];
				}
				// Divide by the baseline kernel weight sum to compute the average
				// We do not need to calculate the kernel weight sum here because we are guaranteed that all neighbors are within bounds
				result[i + j] = static_cast<unsigned char>(sum / baseline_kernel_weight_sum);
			}
			result[i + 3] = src[i + 3]; // Copy alpha channel
		}
		
		// Loop over right edge 
		for (int x = width - kernel_center; x < width; x++)
		{
			// Base pixel offset
			int i = row_offset + (x << 2);

			// Loop over color channels
			for (int j = 0; j < 3; j++)
			{
				// Calculate the offset for the current channel
				int channel_row_offset = row_offset + j;
				// Sum of the neighboring pixels weighted by the kernel
				int sum = 0;
				// Sum of the kernel weights for normalization
				int kernel_weight_sum = 0;
				// Compute the sum
				for (int k = 0; k < kernel_size; k++)
				{
					// Calculate the x-coordinate of the neighboring pixel
					int neighbor_x = x + (k - kernel_center);

					if (neighbor_x >= width)
					{
						continue; // Skip out-of-bounds neighbors
					}

					// Calculate the index of the neighboring pixel in the source image
					int neighbor_index = channel_row_offset + (neighbor_x << 2);
					// Accumulate the weighted sum and the kernel weight sum
					sum += src[neighbor_index] * kernel[k];
					kernel_weight_sum += kernel[k];
				}
				// Divide by the sum of the kernel weights to compute the average
				result[i + j] = static_cast<unsigned char>(sum / kernel_weight_sum);
			}
			result[i + 3] = src[i + 3]; // Copy alpha channel
		}
	}

	return TRUE;
}