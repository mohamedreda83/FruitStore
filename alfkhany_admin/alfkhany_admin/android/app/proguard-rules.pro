# flutter_local_notifications reads its saved notifications with Gson, which needs these names after R8.
-keepattributes Signature,*Annotation*
-keep class com.dexterous.** { *; }
-keep class com.google.gson.reflect.TypeToken { *; }
-keep class * extends com.google.gson.reflect.TypeToken
