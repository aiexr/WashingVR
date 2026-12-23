// OpenXR host adapted from VRTaiko and USC VR. See Quest/licenses.
#include "Renderer.hpp"
#include <algorithm>
#include "Shaders.hpp"
#include <memory>
#include <cmath>
#include <chrono>
#include <stdexcept>

namespace vr
{
static GLuint shader(GLenum type, const char* text)
{
    GLuint id = glCreateShader(type);
    glShaderSource(id, 1, &text, nullptr);
    glCompileShader(id);
    GLint success = 0;
    glGetShaderiv(id, GL_COMPILE_STATUS, &success);
    if (!success)
    {
        char message[1024]{};
        glGetShaderInfoLog(id, sizeof(message), nullptr, message);
        throw std::runtime_error(message);
    }
    return id;
}

void Renderer::init(XrInstance instance, XrSystemId system, AAssetManager* assets)
{
    PFN_xrGetOpenGLESGraphicsRequirementsKHR requirements = nullptr;
    XR(xrGetInstanceProcAddr(instance, "xrGetOpenGLESGraphicsRequirementsKHR",
                             reinterpret_cast<PFN_xrVoidFunction*>(&requirements)));
    XrGraphicsRequirementsOpenGLESKHR supported{XR_TYPE_GRAPHICS_REQUIREMENTS_OPENGL_ES_KHR};
    XR(requirements(instance, system, &supported));

    auto display = binding.display = eglGetDisplay(EGL_DEFAULT_DISPLAY);
    EGLint config[] = {EGL_SURFACE_TYPE,EGL_PBUFFER_BIT, EGL_RENDERABLE_TYPE,EGL_OPENGL_ES3_BIT,
                       EGL_RED_SIZE,8, EGL_GREEN_SIZE,8, EGL_BLUE_SIZE,8, EGL_ALPHA_SIZE,8, EGL_NONE};
    EGLint count = 0;
    if (!eglInitialize(display, nullptr, nullptr) ||
        !eglChooseConfig(display, config, &binding.config, 1, &count) || !count)
        throw std::runtime_error("EGL config");
    EGLint context[] = {EGL_CONTEXT_CLIENT_VERSION,3,EGL_NONE};
    EGLint pbuffer[] = {EGL_WIDTH,16,EGL_HEIGHT,16,EGL_NONE};
    binding.context = eglCreateContext(display, binding.config, EGL_NO_CONTEXT, context);
    surface = eglCreatePbufferSurface(display, binding.config, pbuffer);
    if (!eglMakeCurrent(display, surface, surface, binding.context)) throw std::runtime_error("EGL context");

    program = glCreateProgram();
    auto vs=shader(GL_VERTEX_SHADER,vertexSource);
    auto fs=shader(GL_FRAGMENT_SHADER,fragmentSource);
    glAttachShader(program,vs);
    glAttachShader(program,fs);
    glLinkProgram(program);
    glDeleteShader(vs);
    glDeleteShader(fs);
    GLint ok;
    glGetProgramiv(program,GL_LINK_STATUS,&ok);
    if (!ok)
    {
        char error[1024]{};
        glGetProgramInfoLog(program,sizeof(error),nullptr,error);
        throw std::runtime_error(error);
    }
    glGenFramebuffers(1,&fbo);
    glGenTextures(1,&texture);
    glBindTexture(GL_TEXTURE_2D,texture);
    glTexImage2D(GL_TEXTURE_2D,0,GL_R8,1536,1920,0,GL_RED,GL_UNSIGNED_BYTE,nullptr);
    for (int i=0;i<2;++i)
    {
        auto file=std::unique_ptr<AAsset,decltype(&AAsset_close)>(
            AAssetManager_open(assets,i ? "labels.bin" : "display.bin",AASSET_MODE_BUFFER),AAsset_close);
        if (!file || AAsset_getLength(file.get())!=96+1536*576 || !AAsset_getBuffer(file.get()))
            throw std::runtime_error("Invalid font atlas");
        auto pixels=static_cast<const unsigned char*>(AAsset_getBuffer(file.get()))+96;
        glTexSubImage2D(GL_TEXTURE_2D,0,0,i*576,1536,576,GL_RED,GL_UNSIGNED_BYTE,pixels);
    }
    glGenerateMipmap(GL_TEXTURE_2D);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAX_LEVEL,3);
    glGenTextures(1,&covers);
    glActiveTexture(GL_TEXTURE1);
    glBindTexture(GL_TEXTURE_2D_ARRAY,covers);
    glTexStorage3D(GL_TEXTURE_2D_ARRAY,4,GL_RGBA8,256,256,8);
    glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
    glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glUseProgram(program);
    glUniform1i(glGetUniformLocation(program,"covers"),1);
    glActiveTexture(GL_TEXTURE0);
    for (auto& mesh:meshes)
    {
        glGenVertexArrays(1,&mesh.vao);
        glBindVertexArray(mesh.vao);
        glGenBuffers(1,&mesh.vertices);
        glBindBuffer(GL_ARRAY_BUFFER,mesh.vertices);
        glGenBuffers(1,&mesh.elements);
        glBindBuffer(GL_ELEMENT_ARRAY_BUFFER,mesh.elements);
        for (int i=0;i<4;++i) glEnableVertexAttribArray(i);
        glVertexAttribPointer(0,3,GL_FLOAT,false,sizeof(Vertex),nullptr);
        glVertexAttribPointer(1,4,GL_UNSIGNED_BYTE,true,sizeof(Vertex),(void*)12);
        glVertexAttribPointer(2,3,GL_FLOAT,false,sizeof(Vertex),(void*)16);
        glVertexAttribPointer(3,2,GL_FLOAT,false,sizeof(Vertex),(void*)28);
    }
}

void Renderer::cover(int slot,const unsigned char* pixels)
{
    glActiveTexture(GL_TEXTURE1);
    glBindTexture(GL_TEXTURE_2D_ARRAY,covers);
    glTexSubImage3D(GL_TEXTURE_2D_ARRAY,0,0,0,slot,256,256,1,GL_RGBA,GL_UNSIGNED_BYTE,pixels);
    glGenerateMipmap(GL_TEXTURE_2D_ARRAY);
    glActiveTexture(GL_TEXTURE0);
}

void Renderer::glyph(int slot,const unsigned char* pixels)
{
    glBindTexture(GL_TEXTURE_2D,texture);
    glTexSubImage2D(GL_TEXTURE_2D,0,slot%16*96,(12+slot/16)*96,96,96,GL_RED,GL_UNSIGNED_BYTE,pixels);
    glyphsChanged=true;
}

void Renderer::upload(int slot,const Vertex* vertices,int length,const int* indices,int count)
{
    if (glyphsChanged)
    {
        glBindTexture(GL_TEXTURE_2D,texture);
        glGenerateMipmap(GL_TEXTURE_2D);
        glyphsChanged=false;
    }
    auto& mesh=meshes[slot];
    auto usage=slot>=2 ? GL_STREAM_DRAW : GL_STATIC_DRAW;
    glBindVertexArray(mesh.vao);
    glBindBuffer(GL_ARRAY_BUFFER,mesh.vertices);
    glBufferData(GL_ARRAY_BUFFER,length*sizeof(Vertex),vertices,usage);
    glBufferData(GL_ELEMENT_ARRAY_BUFFER,count*sizeof(int),indices,usage);
    mesh.count=count;
}

void Renderer::createEyes(XrInstance instance, XrSystemId system, XrSession session)
{
    uint32_t count;
    XR(xrEnumerateSwapchainFormats(session,0,&count,nullptr));
    std::vector<int64_t> formats(count);
    XR(xrEnumerateSwapchainFormats(session,count,&count,formats.data()));
    if (std::find(formats.begin(),formats.end(),GL_SRGB8_ALPHA8) == formats.end())
        throw std::runtime_error("Missing sRGB swapchain");
    XrViewConfigurationView sizes[2] = {{XR_TYPE_VIEW_CONFIGURATION_VIEW},{XR_TYPE_VIEW_CONFIGURATION_VIEW}};
    XR(xrEnumerateViewConfigurationViews(instance,system,Stereo,2,&count,sizes));
    if (count != 2) throw std::runtime_error("Expected stereo views");
    for (int i = 0; i < 2; ++i)
    {
        Eye& eye = eyes[i];
        XrSwapchainCreateInfo info{XR_TYPE_SWAPCHAIN_CREATE_INFO};
        info.usageFlags = XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT | XR_SWAPCHAIN_USAGE_SAMPLED_BIT;
        info.format = GL_SRGB8_ALPHA8;
        info.sampleCount = info.faceCount = info.arraySize = info.mipCount = 1;
        info.width = eye.width = sizes[i].recommendedImageRectWidth;
        info.height = eye.height = sizes[i].recommendedImageRectHeight;
        glGenRenderbuffers(1,&eye.depth);
        glBindRenderbuffer(GL_RENDERBUFFER,eye.depth);
        glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,eye.width,eye.height);
        XR(xrCreateSwapchain(session,&info,&eye.chain));
        XR(xrEnumerateSwapchainImages(eye.chain,0,&count,nullptr));
        eye.images.resize(count,{XR_TYPE_SWAPCHAIN_IMAGE_OPENGL_ES_KHR});
        XR(xrEnumerateSwapchainImages(eye.chain,count,&count,
                                      reinterpret_cast<XrSwapchainImageBaseHeader*>(eye.images.data())));
    }
}

void Renderer::render(const SceneState& scene,const XrPosef& origin,const XrView* views,const GlovePose* hands,
                      XrCompositionLayerProjectionView* layers)
{
    gloves.clear();
    if (scene.handModel)
    {
        for (int h=0;h<2;++h) gloves.append(hands[h],h,scene.board);
        if (!gloves.indices.empty())
            upload(3,gloves.vertices.data(),gloves.vertices.size(),gloves.indices.data(),gloves.indices.size());
    }
    glUseProgram(program);
    auto uniform=[&](const char* name){return glGetUniformLocation(program,name);};
    glUniform3f(uniform("board"),scene.board.x,scene.board.y,scene.board.z);
    glUniform1f(uniform("scale"),scene.scale);
    glUniform1f(uniform("_Motion"),scene.moving);
    glUniform1f(uniform("_Travel"),scene.travel);
    glUniform1f(uniform("_Chase"),scene.phase);
    glUniform4fv(uniform("buttons[0]"),2,scene.press);
    for (int i = 0; i < 2; ++i)
    {
        auto& eye = eyes[i];
        uint32_t index;
        XrSwapchainImageWaitInfo wait{XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO};
        wait.timeout = XR_INFINITE_DURATION;
        XR(xrAcquireSwapchainImage(eye.chain,nullptr,&index));
        XR(xrWaitSwapchainImage(eye.chain,&wait));
        // Rebind our draw state after the runtime acquires each eye image.
        glUseProgram(program);
        glActiveTexture(GL_TEXTURE1);
        glBindTexture(GL_TEXTURE_2D_ARRAY,covers);
        glActiveTexture(GL_TEXTURE0);
        glBindTexture(GL_TEXTURE_2D,texture);
        glDisable(GL_BLEND);
        glDepthMask(GL_TRUE);
        glDepthFunc(GL_LEQUAL);
        glEnable(GL_DEPTH_TEST);
        glBindFramebuffer(GL_FRAMEBUFFER,fbo);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,eye.depth);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,eye.images[index].image,0);
        if (glCheckFramebufferStatus(GL_FRAMEBUFFER) != GL_FRAMEBUFFER_COMPLETE)
            throw std::runtime_error("Invalid eye framebuffer");
        glViewport(0,0,eye.width,eye.height);
        glClearColor(0.002f,0.003f,0.012f,1);
        glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
        const auto& view = views[i];
        auto inv = inverse(rotation(view.pose.orientation));
        auto q = inv * rotation(origin.orientation);
        auto delta = rotate(inv, relative(origin.position,view.pose.position));
        glUniform4f(uniform("q"),q.x,q.y,q.z,q.w);
        glUniform3f(uniform("offset"),delta.x,delta.y,delta.z);
        glUniform4f(uniform("fov"),std::tan(view.fov.angleLeft),std::tan(view.fov.angleDown),
                    std::tan(view.fov.angleRight),std::tan(view.fov.angleUp));
        auto pos=rotate(inverse(rotation(origin.orientation)),relative(view.pose.position,origin.position));
        glUniform3f(uniform("eye"),pos.x,pos.y,-pos.z);
        for (int slot=0;slot<3;++slot)
        {
            if (slot==2)
            {
                glDepthMask(GL_FALSE);
                glEnable(GL_BLEND);
                glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
            }
            glUniform1i(uniform("pass"),slot);
            glBindVertexArray(meshes[slot].vao);
            glDrawElements(GL_TRIANGLES,meshes[slot].count,GL_UNSIGNED_INT,nullptr);
        }
        if (!gloves.indices.empty())
        {
            // Resolve the nearest glove surface before blending so overlapping
            // finger joints stay translucent and the playfield remains readable.
            glUniform1i(uniform("pass"),3);
            glBindVertexArray(meshes[3].vao);
            glColorMask(false,false,false,false);
            glDepthMask(GL_TRUE);
            glDrawElements(GL_TRIANGLES,meshes[3].count,GL_UNSIGNED_INT,nullptr);
            glColorMask(true,true,true,true);
            glDepthMask(GL_FALSE);
            glDepthFunc(GL_EQUAL);
            glDrawElements(GL_TRIANGLES,meshes[3].count,GL_UNSIGNED_INT,nullptr);
        }
        GLenum depth=GL_DEPTH_ATTACHMENT;
        glInvalidateFramebuffer(GL_FRAMEBUFFER,1,&depth);
        glFlush();
        XR(xrReleaseSwapchainImage(eye.chain,nullptr));
        layers[i] = {XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW};
        layers[i].pose = view.pose;
        layers[i].fov = view.fov;
        layers[i].subImage = {eye.chain,{{0,0},{eye.width,eye.height}},0};
    }
}

Renderer::~Renderer()
{
    for (auto& eye : eyes) if (eye.chain) xrDestroySwapchain(eye.chain);
    if (binding.context)
    {
        eglMakeCurrent(binding.display,EGL_NO_SURFACE,EGL_NO_SURFACE,EGL_NO_CONTEXT);
        eglDestroyContext(binding.display,binding.context);
    }
    if (surface) eglDestroySurface(binding.display,surface);
    if (binding.display) eglTerminate(binding.display);
}
}
