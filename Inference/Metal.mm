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
                            constant uint2 &shape [[buffer(3)]],
                            uint row [[thread_position_in_grid]]) {
    uint width=shape.x, hidden=shape.y;
    float first[64];
    for (uint h=0; h<hidden; h++) {
        float a = w[width*hidden+h];
        for (uint j=0; j<width; j++) a += x[row*width+j]*w[h*width+j];
        first[h] = tanh(a);
    }
    uint middle=(width+1)*hidden;
    uint count=hidden==64 ? 32 : 16;
    uint heads=middle+(hidden==64 ? (hidden+1)*count : 0);
    float2 y = float2(w[heads+2*count],w[heads+2*count+1]);
    for (uint h=0; h<count; h++) {
        float activation=first[h];
        if (hidden==64) {
            float a=w[middle+hidden*count+h];
            for (uint j=0; j<hidden; j++) a+=first[j]*w[middle+h*hidden+j];
            activation=tanh(a);
        }
        y += activation*float2(w[heads+h], w[heads+count+h]);
    }
    out[row] = float2(y.x, tanh(y.y));
}
)metal";

@interface RedoubtNetwork : NSObject {
@public
    id<MTLCommandQueue> queue;
    id<MTLComputePipelineState> pipeline;
    id<MTLBuffer> weights, output;
    uint32_t shape[2];
}
@end
@implementation RedoubtNetwork
@end

extern "C" void *CreateNetwork(const float *parameters, int size, int width, int hidden) {
    @autoreleasepool {
        if (!parameters || (width!=24 && width!=27) || (hidden!=16 && hidden!=64) ||
            size!=(width+1)*hidden+(hidden==64 ? 65*32+66 : 34)) return nullptr;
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
        net->shape[0]=width;
        net->shape[1]=hidden;
        net->weights = [device newBufferWithBytes:parameters length:size*sizeof(float) options:MTLResourceStorageModeShared];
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
        [encoder setBytes:input length:count*net->shape[0]*sizeof(float) atIndex:1];
        [encoder setBuffer:net->output offset:0 atIndex:2];
        [encoder setBytes:net->shape length:sizeof(net->shape) atIndex:3];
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
