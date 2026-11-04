#include "pch.h"
#include "BlurCpp.Library.h"

BOOL __cdecl Process(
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
	const size_t image_byte_count = static_cast<size_t>(width) * static_cast<size_t>(height) * 4;
	if (static_cast<size_t>(index_end) > image_byte_count)
	{
		return FALSE;
	}
	
	for (int i = index_start; i < index_end; i += 4)
	{
		// Loop over color changels (R, G, B)
		for (int j = 0; j < 3; j++)
		{
			int sum = 0;
			// Compute the sum of the neighboring pixels weighted by the kernel
			for (int k = 0; k < kernel_size; k++)
			{
				// Kernel has to have center value at index (kernel_size - 1) / 2
				// Calculate the index of the neighboring pixel:
				// The kernel is applied in a 1D manner, so we need to calculate the offset for the neighboring pixel
				// i - starting index of the current pixel
				// j - offset for the color channel (0 for R, 1 for G, 2 for B)
				// k - (kernel_size - 1) / 2) - offset for the kernel
				int neighbor_index = i + (k - (kernel_size - 1) / 2) * 4 + j;
				if (neighbor_index < 0 || neighbor_index >= image_byte_count)
				{
					continue; // Skip out-of-bounds neighbors
				}
				sum += src[neighbor_index] * kernel[k];
			}
			result[i + j] = static_cast<unsigned char>(sum / kernel_weight_sum);
		}
		result[i + 3] = src[i + 3]; // Copy alpha channel
	}
	

	return TRUE;
}
