# Image Gaussian Blur

A Gaussian blur image-processing project featuring implementations in **C++ and Assembly**, accompanied by a graphical user interface.

The project explores Gaussian blur algorithms and demonstrates how different low-level programming approaches can be used to process images.

## Features

- **Gaussian Blur** – applies a Gaussian blur effect to images.
- **C++ Implementation** – provides a native C++ implementation of the blur algorithm.
- **Assembly Implementation** – provides an Assembly-based implementation.
- **Graphical User Interface** – allows users to interact with the application through a GUI.
- **Implementation Comparison** – provides a foundation for exploring differences between C++ and Assembly implementations.

## Technologies

- C++
- Assembly
- Visual Studio
- .NET (GUI project)

## Getting Started

### Prerequisites

- Visual Studio with support for the project's solution and build configuration.
- C++ development tools.
- Assembly development tools required by the project.

### Installation

1. Clone the repository:

   ```bash
   git clone https://github.com/TomaszSulzycki0/image-gaussian-blur.git
   ```

2. Navigate to the project directory:

   ```bash
   cd image-gaussian-blur
   ```

3. Open `GaussianBlurProject.slnx` in Visual Studio.

4. Build the solution using Visual Studio.

5. Run the GUI application.

## Project Goals

- Explore image processing and Gaussian blur algorithms.
- Implement image-processing operations in C++ and Assembly.
- Explore low-level programming and performance considerations.
- Provide a graphical interface for interacting with the implementations.

## Performance Comparison

The performance of the C++ and Assembly implementations was evaluated using three image sizes and different thread counts. All experiments used a Gaussian blur with **σ = 8.0**.

The tested images were:

- **Small:** 512 × 512 pixels
- **Medium:** 925 × 1388 pixels
- **Large:** 4680 × 7032 pixels

Execution times were measured in milliseconds (ms). The charts show the average execution times with error bars representing the variability of the measurements.

### Large Image (4680 × 7032)

<img width="1657" height="1833" alt="large" src="https://github.com/user-attachments/assets/c0355c9c-a6a0-44ad-93ec-564610a07643" />

For the largest image, the Assembly implementation consistently outperformed the C++ implementation across all tested thread counts.

The most significant difference occurred with a single thread:
- Assembly: approximately 5,150 ms.
- C++: approximately 7,950 ms.

This represents an approximately **35% reduction in execution time** for Assembly.

The best performance for both implementations was achieved with 8 threads:
- Assembly: approximately 2,930 ms.
- C++: approximately 3,740 ms.

Increasing the number of threads beyond 8 resulted in longer execution times for both implementations. This suggests that additional parallelism introduces overhead that outweighs its benefits.

### Medium Image (925 × 1388)

<img width="1645" height="1717" alt="medium" src="https://github.com/user-attachments/assets/92eb833c-704f-4f38-ab37-567157f35d08" />

For the medium-sized image, the performance difference between the implementations was considerably smaller.

Both implementations achieved their lowest execution times with relatively few threads:
- Assembly reached approximately 370 ms with 2 threads.
- C++ reached approximately 480 ms with 1–2 threads.

At higher thread counts, execution time increased substantially for both implementations. At 64 threads, both required approximately 3 seconds to complete the operation.

The results indicate that increasing the thread count does not necessarily improve performance, particularly when processing smaller workloads.

### Small Image (512 × 512)

<img width="1653" height="1648" alt="small" src="https://github.com/user-attachments/assets/40eeffbe-a4d1-430c-9d30-608194dab193" />

For the smallest image, both implementations demonstrated very similar performance.

The lowest execution times were achieved with a small number of threads:
- Assembly: approximately 190 ms with 1 thread.
- C++: approximately 205 ms with 1 thread.

As the thread count increased, execution time also increased. At 32 and 64 threads, both implementations exhibited significantly worse performance than with a single thread.

The relatively small differences between Assembly and C++ suggest that, for smaller workloads, the choice of implementation has less impact on performance than the overhead associated with parallel execution.

### Overall Comparison

The experiments reveal several important observations:

1. **Assembly performs particularly well on large images.** Its advantage over C++ becomes more noticeable as the workload increases.

2. **The difference is much smaller for medium and small images.** Both implementations achieve comparable execution times, with some configurations favoring Assembly and others C++.

3. **More threads do not always mean better performance.** For medium and small images, increasing the thread count generally results in longer execution times.

4. **The optimal thread count depends on image size.** For the large image, 8 threads provide the best measured performance, whereas smaller images perform best with very few threads.

5. **Parallelization has workload-dependent benefits.** The large image benefits from distributing computation across multiple threads, while the overhead of parallel execution appears to dominate for smaller images.

### Conclusion

The benchmark results demonstrate that the Assembly implementation can provide a meaningful performance advantage over C++ when processing large images. In the largest test, Assembly reduced execution time by approximately 35% in the single-threaded configuration and by approximately 22% with 8 threads.

However, for smaller images, the difference between the implementations becomes negligible in several configurations. Furthermore, increasing the thread count beyond the optimal value can significantly degrade performance.

Overall, the results highlight the importance of considering both implementation efficiency and workload size when optimizing image-processing algorithms.
