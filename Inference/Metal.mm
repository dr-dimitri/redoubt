#import <Foundation/Foundation.h>
#import <Metal/Metal.h>

// One thread per legal option. Only feature extraction, dispatch and the
// ordered argmax remain on the host. Both heads use the ONNX float weights.
static const char *source = R"metal(
#include <metal_stdlib>
using namespace metal;
kernel void redoubt_targets(constant float *w [[buffer(0)]],
                            constant float *x [[buffer(1)]],
                            device float2 *out [[buffer(2)]],
                            uint row [[thread_position_in_grid]]) {
    float2 y = float2(w[432], w[433]);
    for (uint h=0; h<16; h++) {
        float a = w[384+h];
        for (uint j=0; j<24; j++) a += x[row*24+j]*w[h*24+j];
        y += tanh(a)*float2(w[400+h], w[416+h]);
    }
    out[row] = float2(y.x, tanh(y.y));
}
)metal";

@interface RedoubtNetwork : NSObject {
@public
    id<MTLCommandQueue> queue;
    id<MTLComputePipelineState> pipeline;
    id<MTLBuffer> weights, output;
}
@end
@implementation RedoubtNetwork
@end

extern "C" void *CreateNetwork(const float *parameters) {
    @autoreleasepool {
        id<MTLDevice> device = MTLCreateSystemDefaultDevice();
        if (!device) return nullptr;
        MTLCompileOptions *options = [MTLCompileOptions new];
        if (@available(macOS 15.0, *)) options.mathMode = MTLMathModeSafe;
        else options.fastMathEnabled = NO;
        id<MTLLibrary> library = [device newLibraryWithSource:@(source) options:options error:nil];
        id<MTLFunction> kernel = [library newFunctionWithName:@"redoubt_targets"];
        if (!kernel) return nullptr;
        RedoubtNetwork *net = [RedoubtNetwork new];
        net->pipeline = [device newComputePipelineStateWithFunction:kernel error:nil];
        net->queue = [device newCommandQueue];
        net->weights = [device newBufferWithBytes:parameters length:434*sizeof(float) options:MTLResourceStorageModeShared];
        net->output = [device newBufferWithLength:64*sizeof(float) options:MTLResourceStorageModeShared];
        if (!net->pipeline || !net->queue || !net->weights || !net->output) return nullptr;
        return (__bridge_retained void *)net;
    }
}

extern "C" double RunNetwork(void *handle, const float *input, int count, float *logits, float *values) {
    @autoreleasepool {
        if (!handle || count<1 || count>32) return -1;
        RedoubtNetwork *net = (__bridge RedoubtNetwork *)handle;
        id<MTLCommandBuffer> command = [net->queue commandBuffer];
        command.label = @"Redoubt · Zielwahl";
        id<MTLComputeCommandEncoder> encoder = [command computeCommandEncoder];
        if (!encoder) return -1;
        [encoder setComputePipelineState:net->pipeline];
        [encoder setBuffer:net->weights offset:0 atIndex:0];
        [encoder setBytes:input length:count*24*sizeof(float) atIndex:1];
        [encoder setBuffer:net->output offset:0 atIndex:2];
        MTLSize size = MTLSizeMake(count,1,1);
        [encoder dispatchThreads:size threadsPerThreadgroup:size];
        [encoder endEncoding];
        [command commit];
        [command waitUntilCompleted];
        if (command.status!=MTLCommandBufferStatusCompleted) return -1;
        const float *out = (const float *)net->output.contents;
        for (int i=0; i<count; i++) {
            logits[i] = out[2*i];
            values[i] = out[2*i+1];
        }
        // Per-dispatch Metal profiling, separate from CPU wall and viewport time.
        return (command.GPUEndTime-command.GPUStartTime)*1000.0;
    }
}

extern "C" void FreeNetwork(void *handle) {
    CFBridgingRelease(handle);
}
