package com.traigger;

import android.app.*;
import android.content.*;
import android.os.Bundle;
import com.unity3d.player.UnityPlayer;
import java.io.*;

// El selector del sistema permite elegir fotos y archivos sin pedir acceso a toda la galería.
public class FabricPicker extends Fragment {
    public static void open(String target, int part) {
        Activity activity = UnityPlayer.currentActivity;
        activity.runOnUiThread(() -> {
            FabricPicker picker = new FabricPicker();
            Bundle args = new Bundle();
            args.putString("target", target);
            args.putInt("part", part);
            picker.setArguments(args);
            activity.getFragmentManager().beginTransaction().add(picker, "fabric").commit();
        });
    }
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) return;
        Intent intent = new Intent(Intent.ACTION_GET_CONTENT).setType("image/*");
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.putExtra(Intent.EXTRA_MIME_TYPES, new String[]{"image/png","image/jpeg"});
        try { startActivityForResult(Intent.createChooser(intent,"Archivos o fotos"), 1); }
        catch (ActivityNotFoundException e) { finish(""); }
    }
    @Override public void onActivityResult(int request,int result,Intent data) {
        if (result != Activity.RESULT_OK || data == null || data.getData() == null) { finish(null); return; }
        // Copiar sólo la imagen autorizada a la caché temporal de la aplicación.
        File file = new File(getActivity().getCacheDir(),"TraiggerFabric-"+java.util.UUID.randomUUID()+".png");
        try (InputStream input=getActivity().getContentResolver().openInputStream(data.getData());
             OutputStream out=new FileOutputStream(file)) {
            if(input==null)throw new IOException();
            byte[] buf=new byte[32768];
            int total=0,n;
            while((n=input.read(buf))!=-1) {
                total+=n;
                if(total>12*1024*1024)throw new IOException();
                out.write(buf,0,n);
            }
        } catch(Exception e) { file.delete();finish("");return; }
        finish(getArguments().getInt("part")+file.getAbsolutePath());
    }
    private void finish(String path) {
        if(path!=null)UnityPlayer.UnitySendMessage(getArguments().getString("target"),"FabricPicked",path);
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }
}
