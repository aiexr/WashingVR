// OpenXR host adapted from VRTaiko and USC VR. See Quest/licenses.
#include <algorithm>
#include "Renderer.hpp"
#include <android/asset_manager_jni.h>
#include <android/log.h>

#include <cmath>
#include <cstdio>
#include <thread>
#include <chrono>
#include <memory>
#include <stdexcept>

namespace vr
{
#define LOG(...) __android_log_print(ANDROID_LOG_INFO, "WashingVR", __VA_ARGS__)

Rotation inverse(Rotation q) { return {-q.x, -q.y, -q.z, q.w}; }

Rotation operator*(Rotation a, Rotation b)
{
    return {a.w*b.x + a.x*b.w + a.y*b.z - a.z*b.y,
            a.w*b.y - a.x*b.z + a.y*b.w + a.z*b.x,
            a.w*b.z + a.x*b.y - a.y*b.x + a.z*b.w,
            a.w*b.w - a.x*b.x - a.y*b.y - a.z*b.z};
}

Point rotate(Rotation q, Point p)
{
    auto v = q * Rotation{p.x, p.y, p.z, 0} * inverse(q);
    return {v.x, v.y, v.z};
}

void check(XrResult result, const char* operation)
{
    if (XR_FAILED(result))
        throw std::runtime_error(std::string(operation) + " failed " + std::to_string(result));
}

static XrPath path(XrInstance instance, const char* name)
{
    XrPath value;
    XR(xrStringToPath(instance,name,&value));
    return value;
}

// Shared with FrameInput in Host/Controls.cs. Convert OpenXR -Z to game +Z here.
struct Joint { Point position; float radius; };
struct Hand { Point position; int flags; float x,y; Joint joints[XR_HAND_JOINT_COUNT_EXT]; Point aimOrigin, aimDirection; };
struct FrameInput { Hand hands[2]; int menu; };
static_assert(XR_HAND_JOINT_COUNT_EXT==26 && sizeof(FrameInput)==932);

struct Controls
{
    GlovePose poses[2];
    XrActionSet set{};
    XrAction posture[2]{}, trigger[2]{}, grip[2]{}, primary[2]{}, secondary[2]{},
             x[2]{}, y[2]{}, stickClick[2]{}, haptic[2]{}, menu{};
    XrAction aim[2]{};
    XrSpace hands[2]{}, pointers[2]{};
    bool handAim = false;
    XrHandTrackerEXT tracker[2]{};
    PFN_xrLocateHandJointsEXT locate{};
    PFN_xrDestroyHandTrackerEXT destroy{};
    int held[2]{};

    void fingers(XrInstance instance, XrSession session)
    {
        PFN_xrCreateHandTrackerEXT create{};
        if (XR_FAILED(xrGetInstanceProcAddr(instance,"xrCreateHandTrackerEXT",reinterpret_cast<PFN_xrVoidFunction*>(&create))) ||
            XR_FAILED(xrGetInstanceProcAddr(instance,"xrLocateHandJointsEXT",reinterpret_cast<PFN_xrVoidFunction*>(&locate))) ||
            XR_FAILED(xrGetInstanceProcAddr(instance,"xrDestroyHandTrackerEXT",reinterpret_cast<PFN_xrVoidFunction*>(&destroy)))) return;
        for (int h=0; h<2; ++h)
        {
            XrHandTrackerCreateInfoEXT info{XR_TYPE_HAND_TRACKER_CREATE_INFO_EXT,nullptr,
                h ? XR_HAND_RIGHT_EXT : XR_HAND_LEFT_EXT, XR_HAND_JOINT_SET_DEFAULT_EXT};
            if (XR_FAILED(create(session,&info,&tracker[h]))) tracker[h]=nullptr;
        }
    }

    void init(XrInstance instance, XrSession session)
    {
        XrActionSetCreateInfo info{XR_TYPE_ACTION_SET_CREATE_INFO};
        std::snprintf(info.actionSetName,sizeof(info.actionSetName),"rhythm");
        std::snprintf(info.localizedActionSetName,sizeof(info.localizedActionSetName),"Rhythm");
        XR(xrCreateActionSet(instance,&info,&set));
        std::vector<XrActionSuggestedBinding> bindings;
        auto bind = [&](int hand, const char* name, const char* component, XrActionType type)
        {
            XrActionCreateInfo create{XR_TYPE_ACTION_CREATE_INFO};
            create.actionType = type;
            std::snprintf(create.actionName,sizeof(create.actionName),"%s_%s",hand ? "right" : "left",name);
            std::snprintf(create.localizedActionName,sizeof(create.localizedActionName),"%s %s",hand ? "Right" : "Left",name);
            XrAction action;
            XR(xrCreateAction(set,&create,&action));
            std::string binding = hand ? "/user/hand/right/" : "/user/hand/left/";
            binding += type == XR_ACTION_TYPE_VIBRATION_OUTPUT ? "output/" : "input/";
            binding += component;
            bindings.push_back({action,path(instance,binding.c_str())});
            return action;
        };
        for (int h = 0; h < 2; ++h)
        {
            haptic[h] = bind(h,"pulse","haptic",XR_ACTION_TYPE_VIBRATION_OUTPUT);
            grip[h] = bind(h,"grip","squeeze/value",XR_ACTION_TYPE_FLOAT_INPUT);
            primary[h] = bind(h,"primary",h ? "a/click" : "x/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
            secondary[h] = bind(h,"secondary",h ? "b/click" : "y/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
            x[h] = bind(h,"horizontal","thumbstick/x",XR_ACTION_TYPE_FLOAT_INPUT);
            y[h] = bind(h,"vertical","thumbstick/y",XR_ACTION_TYPE_FLOAT_INPUT);
            stickClick[h] = bind(h,"difficulty","thumbstick/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
            trigger[h] = bind(h,"trigger","trigger/value",XR_ACTION_TYPE_FLOAT_INPUT);
            aim[h] = bind(h,"point","aim/pose",XR_ACTION_TYPE_POSE_INPUT);
            posture[h] = bind(h,"pose","grip/pose",XR_ACTION_TYPE_POSE_INPUT);
        }
        menu = bind(0,"menu","menu/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        XrInteractionProfileSuggestedBinding suggested{XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING};
        suggested.interactionProfile = path(instance,"/interaction_profiles/oculus/touch_controller");
        suggested.countSuggestedBindings = bindings.size();
        suggested.suggestedBindings = bindings.data();
        XR(xrSuggestInteractionProfileBindings(instance,&suggested));
        XrSessionActionSetsAttachInfo attach{XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO};
        attach.countActionSets = 1;
        attach.actionSets = &set;
        XR(xrAttachSessionActionSets(session,&attach));
        auto space = [&](XrAction action, XrSpace& result)
        {
            XrActionSpaceCreateInfo create{XR_TYPE_ACTION_SPACE_CREATE_INFO};
            create.action = action;
            create.poseInActionSpace = Identity;
            XR(xrCreateActionSpace(session,&create,&result));
        };
        space(posture[0],hands[0]);
        space(posture[1],hands[1]);
        for (int h=0;h<2;++h) space(aim[h],pointers[h]);
    }

    FrameInput sample(XrSession session, XrSpace local, XrTime time, const XrPosef& origin)
    {
        XrActiveActionSet active{set,XR_NULL_PATH};
        XrActionsSyncInfo sync{XR_TYPE_ACTIONS_SYNC_INFO};
        sync.countActiveActionSets = 1;
        sync.activeActionSets = &active;
        XR(xrSyncActions(session,&sync));
        auto analog = [&](XrAction action)
        {
            XrActionStateGetInfo get{XR_TYPE_ACTION_STATE_GET_INFO,nullptr,action};
            XrActionStateFloat state{XR_TYPE_ACTION_STATE_FLOAT};
            XR(xrGetActionStateFloat(session,&get,&state));
            return state.isActive ? state.currentState : 0.f;
        };
        auto button = [&](XrAction action)
        {
            XrActionStateGetInfo get{XR_TYPE_ACTION_STATE_GET_INFO,nullptr,action};
            XrActionStateBoolean state{XR_TYPE_ACTION_STATE_BOOLEAN};
            XR(xrGetActionStateBoolean(session,&get,&state));
            return state.isActive && state.currentState;
        };
        FrameInput input{};
        input.menu=button(menu);
        const auto inv=inverse(rotation(origin.orientation));
        for (int h=0; h<2; ++h)
        {
            auto& hand=input.hands[h];
            auto& pose=poses[h];
            auto gamePoint=[&](XrVector3f position) {
                auto result=rotate(inv,relative(position,origin.position));
                result.z *= -1;
                return result;
            };
            auto point=[&](const XrPosef& ray) {
                hand.aimOrigin=gamePoint(ray.position);
                hand.aimDirection=rotate(inv*rotation(ray.orientation),{0,0,-1});
                hand.aimDirection.z *= -1;
            };
            XrSpaceLocation location{XR_TYPE_SPACE_LOCATION};
            XR(xrLocateSpace(hands[h],local,time,&location));
            XrVector3f p{};
            if (location.locationFlags & XR_SPACE_LOCATION_POSITION_TRACKED_BIT)
            {
                p=location.pose.position;
                auto down=[&](float value,int mask) { return value >= (held[h]&mask ? .35f : .65f); };
                const float pull=analog(trigger[h]);
                held[h]=(down(pull,1)?1:0) | (down(analog(grip[h]),2)?2:0)
                       | (button(primary[h])?4:0) | (button(secondary[h])?8:0) | (button(stickClick[h])?64:0);
                hand.flags=16|held[h];
                hand.x=analog(x[h]);
                hand.y=analog(y[h]);
                // The grip tip remains the physical contact point, separate from the pointing ray.
                XrSpaceLocation ray{XR_TYPE_SPACE_LOCATION};
                constexpr auto valid=XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_ORIENTATION_VALID_BIT;
                if (XR_SUCCEEDED(xrLocateSpace(pointers[h],local,time,&ray)) &&
                    (ray.locationFlags & valid)==valid) point(ray.pose);
                // The grip pose supplies no finger joints. Mirror a closed grip
                // around the handle, curling the index with the analog trigger.
                if (location.locationFlags & XR_SPACE_LOCATION_ORIENTATION_VALID_BIT)
                {
                    auto at=[&](float x,float y,float z) {
                        Point d=rotate(rotation(location.pose.orientation),{h ? x : -x,y,z});
                        return gamePoint({p.x+d.x,p.y+d.y,p.z+d.z});
                    };
                    pose.wrist=at(.017f,-.036f,.067f);
                    pose.fingers[0]={at(.006f,-.012f,.040f),at(-.022f,.012f,.026f),
                                     at(-.024f,.033f,.007f),at(-.010f,.038f,-.012f)};
                    for (int f=1;f<=4;++f)
                    {
                        float y=.019f-.019f*(f-1), z=-.024f-.32f*y;
                        float bend=f==1 ? pull : 1.f;
                        pose.fingers[f]={at(.035f,y,z+.022f),at(.019f,y,z-.009f),
                                         at(-.005f,y,z-.031f+.024f*bend),at(-.022f,y,z-.042f+.054f*bend)};
                    }
                    // Keep the glove on the grip, but strike with the front of the controller.
                    Point tip=rotate(rotation(location.pose.orientation),{0.f,.018f,-.075f});
                    p={p.x+tip.x,p.y+tip.y,p.z+tip.z};
                }
            }
            else if (tracker[h])
            {
                held[h]=0;
                XrHandJointsLocateInfoEXT info{XR_TYPE_HAND_JOINTS_LOCATE_INFO_EXT,nullptr,local,time};
                XrHandJointLocationEXT joints[XR_HAND_JOINT_COUNT_EXT]{};
                XrHandTrackingAimStateFB ray{XR_TYPE_HAND_TRACKING_AIM_STATE_FB};
                XrHandJointLocationsEXT result{XR_TYPE_HAND_JOINT_LOCATIONS_EXT,handAim ? &ray : nullptr,
                    XR_FALSE,XR_HAND_JOINT_COUNT_EXT,joints};
                if (XR_FAILED(locate(tracker[h],&info,&result)) || !result.isActive) continue;
                // Keep joint identities stable through occlusion. A missing index
                // tip must not disable the rest of the hand.
                constexpr auto tracked=XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_POSITION_TRACKED_BIT;
                for (int i=0;i<XR_HAND_JOINT_COUNT_EXT;++i)
                {
                    if ((joints[i].locationFlags & tracked)!=tracked) continue;
                    hand.joints[i]={gamePoint(joints[i].pose.position),std::clamp(joints[i].radius,.014f,.025f)};
                    hand.flags=32;
                }
                if (!hand.flags) continue;
                if ((ray.status & XR_HAND_TRACKING_AIM_VALID_BIT_FB) &&
                    !(ray.status & XR_HAND_TRACKING_AIM_SYSTEM_GESTURE_BIT_FB))
                {
                    point(ray.aimPose);
                    if (ray.status & XR_HAND_TRACKING_AIM_INDEX_PINCHING_BIT_FB) hand.flags |= 128;
                }
                auto joint=[&](int i) -> std::optional<Point> {
                    if (!(joints[i].locationFlags & XR_SPACE_LOCATION_POSITION_VALID_BIT)) return {};
                    return gamePoint(joints[i].pose.position);
                };
                pose.wrist=joint(XR_HAND_JOINT_WRIST_EXT);
                constexpr int tips[]={XR_HAND_JOINT_THUMB_TIP_EXT,XR_HAND_JOINT_INDEX_TIP_EXT,
                    XR_HAND_JOINT_MIDDLE_TIP_EXT,XR_HAND_JOINT_RING_TIP_EXT,XR_HAND_JOINT_LITTLE_TIP_EXT};
                for (int f=0;f<5;++f)
                    for (int j=0;j<4;++j) pose.fingers[f][j]=joint(tips[f]-3+j);
                continue;
            }
            else continue;
            hand.position=gamePoint(p);
        }
        return input;
    }
};

class App
{
public:
    XrInstance instance{};
    XrSession session{};
    XrSpace local{};
    XrPosef origin = Identity;
    XrSessionState state = XR_SESSION_STATE_UNKNOWN;
    bool running=false, anchored=false, exit=false, interrupted=false;
    Controls controls;
    std::unique_ptr<Renderer> renderer;
    XrView views[2] = {{XR_TYPE_VIEW},{XR_TYPE_VIEW}};
    XrTime displayTime{};
    PFN_xrEnumerateDisplayRefreshRatesFB enumerateRates{};
    PFN_xrRequestDisplayRefreshRateFB requestRate{};
    PFN_xrGetDisplayRefreshRateFB getRate{};

    void events()
    {
        for (;;)
        {
            XrEventDataBuffer event{XR_TYPE_EVENT_DATA_BUFFER};
            auto result = xrPollEvent(instance,&event);
            if (result == XR_EVENT_UNAVAILABLE) return;
            XR(result);
            if (event.type == XR_TYPE_EVENT_DATA_INSTANCE_LOSS_PENDING) { exit = true; return; }
            if (event.type == XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING)
            {
                interrupted=true;
                anchored = false;
            }
            if (event.type != XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED) continue;
            state = reinterpret_cast<XrEventDataSessionStateChanged*>(&event)->state;
            LOG("OpenXR state %d",state);
            if (state != XR_SESSION_STATE_FOCUSED) interrupted=true;
            if (state == XR_SESSION_STATE_READY)
            {
                XrSessionBeginInfo begin{XR_TYPE_SESSION_BEGIN_INFO};
                begin.primaryViewConfigurationType = Stereo;
                XR(xrBeginSession(session,&begin));
                running = true;
                anchored = false;
            }
            if (state == XR_SESSION_STATE_STOPPING)
            {
                XR(xrEndSession(session));
                running = false;
            }
            if (state == XR_SESSION_STATE_EXITING || state == XR_SESSION_STATE_LOSS_PENDING) exit = true;
        }
    }


    // 0 idle, 1 visible, 2 focused. Every visible frame is paired with finish().
    int begin(FrameInput& input)
    {
        controls.poses[0]=controls.poses[1]={};
        events();
        if (exit) return -1;
        if (!running)
        {
            std::this_thread::sleep_for(std::chrono::milliseconds(12));
            return 0;
        }
        XrFrameState frame{XR_TYPE_FRAME_STATE};
        XR(xrWaitFrame(session,nullptr,&frame));
        XR(xrBeginFrame(session,nullptr));
        displayTime=frame.predictedDisplayTime;
        XrViewState pose{XR_TYPE_VIEW_STATE};
        XrViewLocateInfo locate{XR_TYPE_VIEW_LOCATE_INFO,nullptr,Stereo,displayTime,local};
        uint32_t count = 0;
        if (frame.shouldRender) XR(xrLocateViews(session,&locate,&pose,2,&count,views));
        constexpr auto valid = XR_VIEW_STATE_ORIENTATION_VALID_BIT | XR_VIEW_STATE_POSITION_VALID_BIT;
        if (count == 2 && (pose.viewStateFlags & valid) == valid)
        {
            if (!anchored)
            {
                auto a = views[0].pose.position, b = views[1].pose.position;
                origin.position = {(a.x+b.x)/2,(a.y+b.y)/2,(a.z+b.z)/2};
                auto forward = rotate(rotation(views[0].pose.orientation),{0,0,-1});
                float angle = std::atan2(-forward.x,-forward.z) / 2;
                origin.orientation = {0,std::sin(angle),0,std::cos(angle)};
                anchored = true;
                LOG("Stereo origin set");
            }
            if (state!=XR_SESSION_STATE_FOCUSED || interrupted)
            {
                interrupted=false;
                return 1;
            }
            input=controls.sample(session,local,displayTime,origin);
            return 2;
        }
        finish(nullptr);
        return 0;
    }

    void finish(const SceneState* scene)
    {
        XrFrameEndInfo end{XR_TYPE_FRAME_END_INFO};
        end.displayTime=displayTime;
        end.environmentBlendMode=XR_ENVIRONMENT_BLEND_MODE_OPAQUE;
        XrCompositionLayerProjection layer{XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        XrCompositionLayerProjectionView eyes[2];
        auto header=reinterpret_cast<const XrCompositionLayerBaseHeader*>(&layer);
        if (scene)
        {
            renderer->render(*scene,origin,views,controls.poses,eyes);
            layer.space = local;
            layer.viewCount = 2;
            layer.views = eyes;
            end.layerCount = 1;
            end.layers = &header;
        }
        XR(xrEndFrame(session,&end));
    }

    void initialize(JavaVM* vm, jobject activity, AAssetManager* assets)
    {
        PFN_xrInitializeLoaderKHR initialize = nullptr;
        XR(xrGetInstanceProcAddr(XR_NULL_HANDLE,"xrInitializeLoaderKHR",
                                 reinterpret_cast<PFN_xrVoidFunction*>(&initialize)));
        XrLoaderInitInfoAndroidKHR loader{XR_TYPE_LOADER_INIT_INFO_ANDROID_KHR,nullptr,vm,activity};
        XR(initialize(reinterpret_cast<const XrLoaderInitInfoBaseHeaderKHR*>(&loader)));
        XrInstanceCreateInfoAndroidKHR android{XR_TYPE_INSTANCE_CREATE_INFO_ANDROID_KHR,nullptr,vm,activity};
        uint32_t count=0;
        XR(xrEnumerateInstanceExtensionProperties(nullptr,0,&count,nullptr));
        std::vector<XrExtensionProperties> list(count,{XR_TYPE_EXTENSION_PROPERTIES});
        XR(xrEnumerateInstanceExtensionProperties(nullptr,count,&count,list.data()));
        std::vector<const char*> extensions{XR_KHR_ANDROID_CREATE_INSTANCE_EXTENSION_NAME,
                                            XR_KHR_OPENGL_ES_ENABLE_EXTENSION_NAME};
        auto optional = [&](const char* name) {
            for (const auto& item : list)
                if (std::string(item.extensionName)==name)
                {
                    extensions.push_back(name);
                    return true;
                }
            return false;
        };
        bool tracking = optional(XR_EXT_HAND_TRACKING_EXTENSION_NAME);
        controls.handAim = tracking && optional(XR_FB_HAND_TRACKING_AIM_EXTENSION_NAME);
        bool refresh = optional(XR_FB_DISPLAY_REFRESH_RATE_EXTENSION_NAME);
        XrInstanceCreateInfo info{XR_TYPE_INSTANCE_CREATE_INFO,&android};
        info.applicationInfo.apiVersion = XR_MAKE_VERSION(1,0,34);
        std::snprintf(info.applicationInfo.applicationName,sizeof(info.applicationInfo.applicationName),"WashingVR");
        info.enabledExtensionCount = static_cast<uint32_t>(extensions.size());
        info.enabledExtensionNames = extensions.data();
        XR(xrCreateInstance(&info,&instance));
        if (refresh)
        {
            auto load = [&](const char* name, auto& fn) {
                return XR_SUCCEEDED(xrGetInstanceProcAddr(instance,name,
                    reinterpret_cast<PFN_xrVoidFunction*>(&fn))) && fn;
            };
            // Do not make startup depend on optional display controls.
            if (!load("xrEnumerateDisplayRefreshRatesFB",enumerateRates) ||
                !load("xrRequestDisplayRefreshRateFB",requestRate) ||
                !load("xrGetDisplayRefreshRateFB",getRate))
                enumerateRates = nullptr;
        }
        XrSystemId system;
        XrSystemGetInfo get{XR_TYPE_SYSTEM_GET_INFO,nullptr,XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY};
        XR(xrGetSystem(instance,&get,&system));
        renderer = std::make_unique<Renderer>();
        renderer->init(instance,system,assets);
        XrSessionCreateInfo create{XR_TYPE_SESSION_CREATE_INFO,&renderer->binding,0,system};
        XR(xrCreateSession(instance,&create,&session));
        XrReferenceSpaceCreateInfo space{XR_TYPE_REFERENCE_SPACE_CREATE_INFO,nullptr,XR_REFERENCE_SPACE_TYPE_LOCAL,Identity};
        XR(xrCreateReferenceSpace(session,&space,&local));
        controls.init(instance,session);
        if (tracking) controls.fingers(instance,session);
        renderer->createEyes(instance,system,session);
    }

    ~App()
    {
        for (auto tracker:controls.tracker) if (tracker) controls.destroy(tracker);
        renderer.reset();
        if (session) xrDestroySession(session);
        if (controls.set) xrDestroyActionSet(controls.set);
        if (instance) xrDestroyInstance(instance);
    }
};
}


extern "C" vr::App* quest_create(JNIEnv* env, jobject activity, jobject assets)
{
    try
    {
        JavaVM* vm=nullptr;
        env->GetJavaVM(&vm);
        auto app=std::make_unique<vr::App>();
        app->initialize(vm,activity,AAssetManager_fromJava(env,assets));
        return app.release();
    }
    catch (const std::exception& e) { LOG("%s",e.what()); return nullptr; }
}

extern "C" int quest_begin(vr::App* app,vr::FrameInput* input)
{
    try { return app->begin(*input); }
    catch (const std::exception& e) { LOG("%s",e.what()); return -2; }
}

extern "C" int quest_refresh_rates(vr::App* app,uint32_t capacity,float* rates)
{
    uint32_t count = 0;
    if (!app->enumerateRates ||
        XR_FAILED(app->enumerateRates(app->session,capacity,&count,rates))) return 0;
    return static_cast<int>(count);
}

extern "C" float quest_current_rate(vr::App* app)
{
    float hz = 0;
    return app->getRate && XR_SUCCEEDED(app->getRate(app->session,&hz)) ? hz : 0;
}

extern "C" int quest_request_rate(vr::App* app,float hz)
{
    if (!app->requestRate) return 0;
    XrResult result = app->requestRate(app->session,hz);
    LOG("Refresh rate request %.2f Hz, result %d",hz,result);
    return XR_SUCCEEDED(result) ? 1 : 0;
}

extern "C" int quest_finish(vr::App* app,const vr::SceneState* scene)
{
    try { app->finish(scene); return 0; }
    catch (const std::exception& e) { LOG("%s",e.what()); return -1; }
}

extern "C" void quest_upload(vr::App* app,int slot,const vr::Vertex* vertices,int length,const int* indices,int count)
{
    app->renderer->upload(slot,vertices,length,indices,count);
}

extern "C" void quest_cover(vr::App* app,int slot,const unsigned char* pixels)
{
    app->renderer->cover(slot,pixels);
}

extern "C" void quest_glyph(vr::App* app,int slot,const unsigned char* pixels)
{
    app->renderer->glyph(slot,pixels);
}

extern "C" void quest_pulse(vr::App* app,int hand,float strength,float duration)
{
    if (app->state!=XR_SESSION_STATE_FOCUSED) return;
    XrHapticActionInfo action{XR_TYPE_HAPTIC_ACTION_INFO,nullptr,app->controls.haptic[hand]};
    if (duration<=0) { xrStopHapticFeedback(app->session,&action); return; }
    XrHapticVibration vibration{XR_TYPE_HAPTIC_VIBRATION,nullptr,XrDuration(duration*1e9),XR_FREQUENCY_UNSPECIFIED,strength};
    xrApplyHapticFeedback(app->session,&action,reinterpret_cast<const XrHapticBaseHeader*>(&vibration));
}

extern "C" void quest_center(vr::App* app) { app->anchored=false; }
extern "C" void quest_destroy(vr::App* app) { delete app; }
