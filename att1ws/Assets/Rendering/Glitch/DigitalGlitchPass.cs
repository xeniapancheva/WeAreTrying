using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Glitch
{
    sealed class DigitalGlitchPass : ScriptableRenderPass
    {
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var cameraData = frameData.Get<UniversalCameraData>();
            if (!cameraData.resolveFinalTarget) return;
            var controller = DigitalGlitchController.Instance;
            if (controller == null || !controller.enabled || !controller.IsActive) return;

            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var source = resourceData.activeColorTexture;
            if (!source.IsValid()) return;

            var desc = renderGraph.GetTextureDesc(source);
            controller.PrepareBuffers(desc.format);

            int writtenIndex = 0;
            if (controller.NeedsInitialHistory)
            {
                var handles = controller.HistoryHandles;
                var blitMat = Blitter.GetBlitMaterial(TextureDimension.Tex2D);
                if (handles.frame1 != null)
                {
                    var imp1 = renderGraph.ImportTexture(handles.frame1);
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, imp1, blitMat, 0), passName: "Glitch (History Init 1)");
                }
                if (handles.frame2 != null)
                {
                    var imp2 = renderGraph.ImportTexture(handles.frame2);
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, imp2, blitMat, 0), passName: "Glitch (History Init 2)");
                }
                controller.MarkHistoryInitialized();
                // Skip applying glitch on the single seed frame so history buffers are valid before sampling
                return;
            }
            else
            {
                var history = controller.ConsumeHistoryFrame(out writtenIndex);
                if (history != null)
                {
                    var imported = renderGraph.ImportTexture(history);
                    var mat = Blitter.GetBlitMaterial(TextureDimension.Tex2D);
                    var param = new RenderGraphUtils.BlitMaterialParameters(source, imported, mat, 0);
                    renderGraph.AddBlitPass(param, passName: "Glitch (History)");
                }
            }

            if (!controller.IsActive) return;

            desc.name = "_DigitalGlitchColor";
            desc.clearBuffer = false;
            desc.depthBufferBits = 0;
            var dest = renderGraph.CreateTexture(desc);

            var glitch = controller.UpdateMaterial(desc.width, desc.height, writtenIndex);
            var blit = new RenderGraphUtils.BlitMaterialParameters(source, dest, glitch, 0);
            renderGraph.AddBlitPass(blit, passName: "Glitch (Digital)");

            resourceData.cameraColor = dest;
        }
    }
}
