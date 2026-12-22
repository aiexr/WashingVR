// OpenXR host adapted from VRTaiko and USC VR. See Quest/licenses.
#pragma once
#include <vector>
#include <string>

#define XR_USE_PLATFORM_ANDROID
#define XR_USE_GRAPHICS_API_OPENGL_ES
#include <jni.h>
#include <android/asset_manager.h>
#include <EGL/egl.h>
#include <GLES3/gl3.h>
#include <openxr/openxr.h>
#include <openxr/openxr_platform.h>

namespace vr
{
struct Rotation { float x=0, y=0, z=0, w=1; };
struct Point { float x=0, y=0, z=0; };
Rotation inverse(Rotation q);
Rotation operator*(Rotation a, Rotation b);
Point rotate(Rotation q, Point p);
void check(XrResult result, const char* operation);
#define XR(call) check((call), #call)
constexpr auto Stereo = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO;
constexpr XrPosef Identity = {{0,0,0,1},{0,0,0}};
inline Rotation rotation(XrQuaternionf q) { return {q.x,q.y,q.z,q.w}; }
inline Point relative(XrVector3f a, XrVector3f b) { return {a.x-b.x,a.y-b.y,a.z-b.z}; }

struct Point3 { float x,y,z; };
struct Vertex { Point3 point; unsigned char rgba[4]; Point3 normal; float u,v; };
static_assert(sizeof(Vertex)==36);
struct SceneState { Point3 board; float scale, moving, phase, travel, press[8]; };
static_assert(sizeof(SceneState)==60);
struct Mesh { GLuint vao{}, vertices{}, elements{}; int count{}; };
class Renderer
{
public:
    XrGraphicsBindingOpenGLESAndroidKHR binding{XR_TYPE_GRAPHICS_BINDING_OPENGL_ES_ANDROID_KHR};
    void init(XrInstance instance, XrSystemId system, AAssetManager* assets);
    void createEyes(XrInstance instance, XrSystemId system, XrSession session);
    void render(const SceneState& scene, const XrPosef& origin, const XrView* views,
                XrCompositionLayerProjectionView* layers);
    void upload(int slot, const Vertex* vertices, int length, const int* indices, int count);
    void glyph(int slot, const unsigned char* pixels);
    ~Renderer();

private:
    struct Eye
    {
        XrSwapchain chain{};
        GLuint depth=0;
        int width = 0, height = 0;
        std::vector<XrSwapchainImageOpenGLESKHR> images;
    };
    Eye eyes[2];
    Mesh meshes[3]{};
    EGLSurface surface = EGL_NO_SURFACE;
    bool glyphsChanged{};
    GLuint program{}, fbo{}, texture{};
};
}
